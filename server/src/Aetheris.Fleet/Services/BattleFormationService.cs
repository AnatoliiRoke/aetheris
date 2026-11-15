using Aetheris.Core.Configuration;
using Aetheris.Core.Data;
using Aetheris.Core.Errors;
using Aetheris.Core.Time;
using Aetheris.Fleet.Abstractions;
using Aetheris.Fleet.Api;
using Aetheris.Fleet.Data;
using Aetheris.Fleet.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Aetheris.Fleet.Services;

/// <summary>
/// The battle formations of the fleets (task 00071): reads them, saves them with a version guard,
/// makes, copies and deletes them, and keeps every formation in step with the ships of its fleet.
/// </summary>
/// <remarks>
/// A formation holds each ship of its fleet in exactly one squadron. A change of the ships of the
/// fleet is carried into all the formations of that fleet by <see cref="SyncAsync"/> in a fixed
/// number of queries, never one query for a ship. A ship that is lost through another way (a ship
/// taken apart) leaves its squadrons by the cascade of the database, and the next read puts the
/// formation right.
/// </remarks>
public sealed class BattleFormationService
{
    /// <summary>The key of the setting: how many formations a fleet may have.</summary>
    public const string FormationMaxKey = "combat.formation_max";

    /// <summary>The key of the setting: how many squadrons a formation may have.</summary>
    public const string SquadronMaxKey = "combat.squadron_max";

    /// <summary>
    /// The name of a formation or a squadron the server makes by itself: empty. The text that stands in for it
    /// is in the language of the player, so the client shows it; the server holds no text of a language.
    /// </summary>
    public const string UnnamedName = "";

    /// <summary>The place a new squadron stands at in the deployment zone: the middle of it.</summary>
    private const float DefaultDeploy = 0.5f;

    private readonly FleetDbContext _dbContext;
    private readonly FleetUnitOfWork _unitOfWork;
    private readonly IBattleReferenceCodes _references;
    private readonly IGameConfig _config;
    private readonly IGameClock _clock;
    private readonly IDatabaseSession _session;

    /// <summary>
    /// Initializes a new instance of the <see cref="BattleFormationService"/> class.
    /// </summary>
    /// <param name="dbContext">The fleet context.</param>
    /// <param name="unitOfWork">The unit of the transaction.</param>
    /// <param name="references">The codes of the behaviors and of the rules of the targets.</param>
    /// <param name="config">The game configuration.</param>
    /// <param name="clock">The game clock.</param>
    /// <param name="session">The connection of the request.</param>
    public BattleFormationService(
        FleetDbContext dbContext,
        FleetUnitOfWork unitOfWork,
        IBattleReferenceCodes references,
        IGameConfig config,
        IGameClock clock,
        IDatabaseSession session)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(references);
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(session);

        _dbContext = dbContext;
        _unitOfWork = unitOfWork;
        _references = references;
        _config = config;
        _clock = clock;
        _session = session;
    }

    /// <summary>
    /// Reads the battle formations of a fleet of a player with the limits of the settings.
    /// </summary>
    /// <param name="playerId">The player.</param>
    /// <param name="fleetId">The fleet.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The formations.</returns>
    public async Task<BattleFormationsViewDto> GetAsync(string playerId, long fleetId, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(playerId);

        await LoadOwnedFleetAsync(playerId, fleetId, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<BattleFormationDto> formations = await ReadForBattleAsync(fleetId, cancellationToken).ConfigureAwait(false);

        return await WithReferencesAsync(fleetId, formations, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Reads the battle formations of a fleet for a battle. A formation that is not in step with the
    /// ships of the fleet is put right first.
    /// </summary>
    /// <param name="fleetId">The fleet.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The formations, in their order.</returns>
    public async Task<IReadOnlyList<BattleFormationDto>> ReadForBattleAsync(long fleetId, CancellationToken cancellationToken)
    {
        List<long> shipIds = await FleetShipIdsAsync(fleetId, cancellationToken).ConfigureAwait(false);
        List<FleetBattleFormationEntity> formations = await LoadFormationsAsync(fleetId, tracked: false, cancellationToken).ConfigureAwait(false);

        if (!IsInStep(formations, shipIds))
        {
            string? ownerId = await _dbContext.Fleets.AsNoTracking()
                .Where(fleet => fleet.Id == fleetId)
                .Select(fleet => fleet.PlayerId)
                .SingleOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false);

            if (ownerId is null)
            {
                return [];
            }

            if (_session.CurrentTransaction is null)
            {
                // A plain read has no transaction: the repair takes its own, under the lock of the player,
                // so two reads at once do not both make the default formation.
                await _unitOfWork.RunAsync(
                    async () =>
                    {
                        await FleetLocks.LockPlayerAsync(_dbContext, ownerId, cancellationToken).ConfigureAwait(false);
                        await SyncAsync(fleetId, cancellationToken).ConfigureAwait(false);

                        return 0;
                    },
                    cancellationToken).ConfigureAwait(false);
            }
            else
            {
                await InTransactionAsync(() => SyncAsync(fleetId, cancellationToken), cancellationToken).ConfigureAwait(false);
            }

            formations = await LoadFormationsAsync(fleetId, tracked: false, cancellationToken).ConfigureAwait(false);
        }

        return [.. formations.Select(ToDto)];
    }

    /// <summary>
    /// Writes the whole content of a formation. The version the player read must still be the version of the formation.
    /// </summary>
    /// <param name="playerId">The player.</param>
    /// <param name="fleetId">The fleet.</param>
    /// <param name="formationId">The formation.</param>
    /// <param name="input">The new content.</param>
    /// <param name="expectedVersion">The version the player read.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The formations after the change.</returns>
    public Task<BattleFormationsViewDto> SaveAsync(
        string playerId,
        long fleetId,
        long formationId,
        SaveBattleFormationInput input,
        int expectedVersion,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(playerId);
        ArgumentNullException.ThrowIfNull(input);

        return _unitOfWork.RunAsync(
            async () =>
            {
                FleetEntity fleet = await LockedFleetAsync(playerId, fleetId, cancellationToken).ConfigureAwait(false);
                await SyncAsync(fleet.Id, cancellationToken).ConfigureAwait(false);
                FleetBattleFormationEntity formation = await LoadOwnFormationAsync(fleet.Id, formationId, cancellationToken).ConfigureAwait(false);

                if (formation.Version != expectedVersion)
                {
                    throw new GameException(FleetErrorCodes.FormationConflict, "The formation was changed since it was read.");
                }

                List<long> shipIds = await FleetShipIdsAsync(fleet.Id, cancellationToken).ConfigureAwait(false);
                BattleReferenceCodes codes = await _references.GetAsync(cancellationToken).ConfigureAwait(false);
                SaveBattleFormationInput clean = BattleFormationValidator.Validate(input, shipIds, codes, SquadronMax());

                // The old squadrons go first, and the new ones are written after, so the unique place of a
                // squadron in its formation never meets the old row.
                _dbContext.BattleSquadrons.RemoveRange(formation.SquadronIds);
                await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                formation.SquadronIds.Clear();

                formation.Name = clean.Name!;
                formation.UpdatedAt = _clock.GameNow;
                formation.Version++;
                AddSquadrons(formation, clean.Squadrons!);
                await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

                return await ViewAsync(fleet.Id, cancellationToken).ConfigureAwait(false);
            },
            cancellationToken);
    }

    /// <summary>
    /// Writes the content of a formation from a battle (task 00065): the squadrons the player arranged
    /// in the battle become the formation of the fleet. The fleet is in the battle, so the check of the
    /// player's own edit is not made; the content is checked like any save, and the version is raised.
    /// The caller is the battle module, inside its transaction.
    /// </summary>
    /// <param name="fleetId">The fleet.</param>
    /// <param name="formationId">The formation that is overwritten.</param>
    /// <param name="input">The new content.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A task that completes when the formation is written.</returns>
    public Task SaveFromBattleAsync(long fleetId, long formationId, SaveBattleFormationInput input, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);

        return InTransactionAsync(
            async () =>
            {
                await SyncAsync(fleetId, cancellationToken).ConfigureAwait(false);
                FleetBattleFormationEntity formation = await LoadOwnFormationAsync(fleetId, formationId, cancellationToken).ConfigureAwait(false);
                List<long> shipIds = await FleetShipIdsAsync(fleetId, cancellationToken).ConfigureAwait(false);
                BattleReferenceCodes codes = await _references.GetAsync(cancellationToken).ConfigureAwait(false);
                SaveBattleFormationInput clean = BattleFormationValidator.Validate(input, shipIds, codes, SquadronMax());

                _dbContext.BattleSquadrons.RemoveRange(formation.SquadronIds);
                await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                formation.SquadronIds.Clear();

                formation.Name = clean.Name!;
                formation.UpdatedAt = _clock.GameNow;
                formation.Version++;
                AddSquadrons(formation, clean.Squadrons!);
                await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            },
            cancellationToken);
    }

    /// <summary>
    /// Makes a formation, empty or as a copy of another formation of the same fleet.
    /// </summary>
    /// <param name="playerId">The player.</param>
    /// <param name="fleetId">The fleet.</param>
    /// <param name="name">The name of the new formation.</param>
    /// <param name="copyFromFormationId">The formation to copy, or <see langword="null"/> for one that holds all ships in one squadron.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The formations after the change.</returns>
    public Task<BattleFormationsViewDto> CreateAsync(
        string playerId,
        long fleetId,
        string? name,
        long? copyFromFormationId,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(playerId);

        string cleanName = BattleFormationValidator.CleanName(name);

        return _unitOfWork.RunAsync(
            async () =>
            {
                FleetEntity fleet = await LockedFleetAsync(playerId, fleetId, cancellationToken).ConfigureAwait(false);
                await SyncAsync(fleet.Id, cancellationToken).ConfigureAwait(false);
                List<FleetBattleFormationEntity> formations = await LoadFormationsAsync(fleet.Id, tracked: true, cancellationToken).ConfigureAwait(false);

                if (formations.Count >= FormationMax())
                {
                    throw new GameException(FleetErrorCodes.FormationLimit, "The fleet has as many formations as the settings allow.");
                }

                FleetBattleFormationEntity? source = copyFromFormationId is null
                    ? formations.OrderByDescending(entry => entry.IsDefault).First()
                    : formations.SingleOrDefault(entry => entry.Id == copyFromFormationId.Value)
                        ?? throw new GameException(FleetErrorCodes.FormationUnknown, "The formation does not exist.");

                FleetBattleFormationEntity created = NewFormation(fleet.Id, cleanName, NextPosition(formations), isDefault: false);

                if (copyFromFormationId is null)
                {
                    BattleReferenceCodes codes = await _references.GetAsync(cancellationToken).ConfigureAwait(false);
                    List<long> shipIds = await FleetShipIdsAsync(fleet.Id, cancellationToken).ConfigureAwait(false);
                    created.SquadronIds.Add(NewSquadron(UnnamedName, 1, codes, shipIds));
                }
                else
                {
                    CopySquadrons(source, created, source.SquadronIds.SelectMany(entry => entry.ShipIds).Select(entry => entry.ShipId).ToHashSet());
                }

                await AddFormationAsync(created, cancellationToken).ConfigureAwait(false);

                return await ViewAsync(fleet.Id, cancellationToken).ConfigureAwait(false);
            },
            cancellationToken);
    }

    /// <summary>
    /// Copies a formation of another fleet of the same player into this fleet. The squadrons are matched by
    /// the projects of the ships: a ship goes to a squadron that held a ship of its project, and a ship
    /// that matches none goes to the first squadron.
    /// </summary>
    /// <param name="playerId">The player.</param>
    /// <param name="fleetId">The fleet that receives the formation.</param>
    /// <param name="sourceFleetId">The fleet the formation is taken from.</param>
    /// <param name="sourceFormationId">The formation to copy.</param>
    /// <param name="name">The name of the new formation.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The formations of the receiving fleet after the change.</returns>
    public Task<BattleFormationsViewDto> CopyFromAsync(
        string playerId,
        long fleetId,
        long sourceFleetId,
        long sourceFormationId,
        string? name,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(playerId);

        string cleanName = BattleFormationValidator.CleanName(name);

        return _unitOfWork.RunAsync(
            async () =>
            {
                FleetEntity fleet = await LockedFleetAsync(playerId, fleetId, cancellationToken).ConfigureAwait(false);
                FleetEntity source = await LoadOwnedFleetAsync(playerId, sourceFleetId, cancellationToken).ConfigureAwait(false);
                await SyncAsync(fleet.Id, cancellationToken).ConfigureAwait(false);
                await SyncAsync(source.Id, cancellationToken).ConfigureAwait(false);

                List<FleetBattleFormationEntity> formations = await LoadFormationsAsync(fleet.Id, tracked: true, cancellationToken).ConfigureAwait(false);

                if (formations.Count >= FormationMax())
                {
                    throw new GameException(FleetErrorCodes.FormationLimit, "The fleet has as many formations as the settings allow.");
                }

                FleetBattleFormationEntity from = (await LoadFormationsAsync(source.Id, tracked: false, cancellationToken).ConfigureAwait(false))
                    .SingleOrDefault(entry => entry.Id == sourceFormationId)
                    ?? throw new GameException(FleetErrorCodes.FormationUnknown, "The formation does not exist.");

                List<long> targetShipIds = await FleetShipIdsAsync(fleet.Id, cancellationToken).ConfigureAwait(false);
                List<long> sourceShipIds = [.. from.SquadronIds.SelectMany(entry => entry.ShipIds).Select(entry => entry.ShipId)];
                Dictionary<long, long> designOf = await DesignsAsync([.. targetShipIds, .. sourceShipIds], cancellationToken).ConfigureAwait(false);

                FleetBattleFormationEntity created = NewFormation(fleet.Id, cleanName, NextPosition(formations), isDefault: false);
                MatchSquadrons(from, created, targetShipIds, designOf);

                await AddFormationAsync(created, cancellationToken).ConfigureAwait(false);

                return await ViewAsync(fleet.Id, cancellationToken).ConfigureAwait(false);
            },
            cancellationToken);
    }

    /// <summary>
    /// Deletes a formation. The default formation cannot be deleted: another one is made the default first.
    /// </summary>
    /// <param name="playerId">The player.</param>
    /// <param name="fleetId">The fleet.</param>
    /// <param name="formationId">The formation.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The formations after the change.</returns>
    public Task<BattleFormationsViewDto> DeleteAsync(
        string playerId,
        long fleetId,
        long formationId,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(playerId);

        return _unitOfWork.RunAsync(
            async () =>
            {
                FleetEntity fleet = await LockedFleetAsync(playerId, fleetId, cancellationToken).ConfigureAwait(false);
                await SyncAsync(fleet.Id, cancellationToken).ConfigureAwait(false);
                FleetBattleFormationEntity formation = await LoadOwnFormationAsync(fleet.Id, formationId, cancellationToken).ConfigureAwait(false);

                if (formation.IsDefault)
                {
                    throw new GameException(FleetErrorCodes.FormationDefaultLast, "The default formation cannot be deleted: make another one the default first.");
                }

                _dbContext.BattleFormations.Remove(formation);
                await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

                return await ViewAsync(fleet.Id, cancellationToken).ConfigureAwait(false);
            },
            cancellationToken);
    }

    /// <summary>
    /// Makes a formation the default one of its fleet.
    /// </summary>
    /// <param name="playerId">The player.</param>
    /// <param name="fleetId">The fleet.</param>
    /// <param name="formationId">The formation.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The formations after the change.</returns>
    public Task<BattleFormationsViewDto> SetDefaultAsync(
        string playerId,
        long fleetId,
        long formationId,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(playerId);

        return _unitOfWork.RunAsync(
            async () =>
            {
                FleetEntity fleet = await LockedFleetAsync(playerId, fleetId, cancellationToken).ConfigureAwait(false);
                await SyncAsync(fleet.Id, cancellationToken).ConfigureAwait(false);
                List<FleetBattleFormationEntity> formations = await LoadFormationsAsync(fleet.Id, tracked: true, cancellationToken).ConfigureAwait(false);
                FleetBattleFormationEntity chosen = formations.SingleOrDefault(entry => entry.Id == formationId)
                    ?? throw new GameException(FleetErrorCodes.FormationUnknown, "The formation does not exist.");

                if (!chosen.IsDefault)
                {
                    // The old default goes first: the database allows one default per fleet at any moment.
                    foreach (FleetBattleFormationEntity entry in formations.Where(entry => entry.IsDefault))
                    {
                        entry.IsDefault = false;
                    }

                    await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                    chosen.IsDefault = true;
                    chosen.UpdatedAt = _clock.GameNow;
                    chosen.Version++;
                    await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                }

                return await ViewAsync(fleet.Id, cancellationToken).ConfigureAwait(false);
            },
            cancellationToken);
    }

    /// <summary>
    /// Puts the formations of a fleet in step with its ships: a ship that left is taken out of every
    /// squadron, a ship that joined goes to the squadron that holds a ship of its project (otherwise to
    /// the first squadron), an empty squadron is deleted (the last one stays), and a fleet without
    /// formations gets the default one. The caller holds the transaction and the lock of the player.
    /// </summary>
    /// <param name="fleetId">The fleet.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A task that completes when the changes are saved.</returns>
    public async Task SyncAsync(long fleetId, CancellationToken cancellationToken)
    {
        List<long> shipIds = await FleetShipIdsAsync(fleetId, cancellationToken).ConfigureAwait(false);
        List<FleetBattleFormationEntity> formations = await LoadFormationsAsync(fleetId, tracked: true, cancellationToken).ConfigureAwait(false);

        if (IsInStep(formations, shipIds))
        {
            return;
        }

        BattleReferenceCodes codes = await _references.GetAsync(cancellationToken).ConfigureAwait(false);
        Dictionary<long, long> designOf = await DesignsAsync(shipIds, cancellationToken).ConfigureAwait(false);
        HashSet<long> current = [.. shipIds];

        if (formations.Count == 0)
        {
            FleetBattleFormationEntity created = NewFormation(fleetId, UnnamedName, 1, isDefault: true);
            created.SquadronIds.Add(NewSquadron(UnnamedName, 1, codes, shipIds));
            await AddFormationAsync(created, cancellationToken).ConfigureAwait(false);

            return;
        }

        foreach (FleetBattleFormationEntity formation in formations)
        {
            // A ship that left the fleet leaves its squadron.
            foreach (FleetBattleSquadronEntity squadron in formation.SquadronIds)
            {
                _dbContext.BattleSquadronShips.RemoveRange(squadron.ShipIds.Where(entry => !current.Contains(entry.ShipId)));
                squadron.ShipIds.RemoveAll(entry => !current.Contains(entry.ShipId));
            }

            // A ship that joined goes to the squadron with a ship of the same project, else to the first squadron.
            HashSet<long> held = [.. formation.SquadronIds.SelectMany(entry => entry.ShipIds).Select(entry => entry.ShipId)];

            foreach (long shipId in shipIds.Where(shipId => !held.Contains(shipId)))
            {
                FleetBattleSquadronEntity target = formation.SquadronIds
                    .FirstOrDefault(entry => entry.ShipIds.Any(member => designOf.GetValueOrDefault(member.ShipId) == designOf.GetValueOrDefault(shipId)))
                    ?? formation.SquadronIds.OrderBy(entry => entry.Position).First();

                target.ShipIds.Add(new FleetBattleSquadronShipEntity { FormationId = formation.Id, ShipId = shipId });
            }

            // An empty squadron is deleted, and the last squadron stays.
            List<FleetBattleSquadronEntity> empty = [.. formation.SquadronIds.Where(entry => entry.ShipIds.Count == 0)];

            if (shipIds.Count > 0 && empty.Count > 0)
            {
                IEnumerable<FleetBattleSquadronEntity> removable = empty.Count == formation.SquadronIds.Count ? empty.Skip(1) : empty;

                foreach (FleetBattleSquadronEntity squadron in removable)
                {
                    _dbContext.BattleSquadrons.Remove(squadron);
                    formation.SquadronIds.Remove(squadron);
                }
            }
        }

        // Exactly one formation is the default one: the first of the list when the database lost it.
        if (!formations.Any(entry => entry.IsDefault))
        {
            formations.OrderBy(entry => entry.Position).First().IsDefault = true;
        }

        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Writes a new formation with its squadrons. The ships of the squadrons carry the identifier of
    /// the formation, so the formation is written first and the squadrons after it.
    /// </summary>
    private async Task AddFormationAsync(FleetBattleFormationEntity formation, CancellationToken cancellationToken)
    {
        List<FleetBattleSquadronEntity> squadrons = [.. formation.SquadronIds];
        formation.SquadronIds.Clear();
        _dbContext.BattleFormations.Add(formation);
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        foreach (FleetBattleSquadronEntity squadron in squadrons)
        {
            foreach (FleetBattleSquadronShipEntity ship in squadron.ShipIds)
            {
                ship.FormationId = formation.Id;
            }

            formation.SquadronIds.Add(squadron);
        }

        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static FleetBattleFormationEntity NewFormation(long fleetId, string name, short position, bool isDefault)
    {
        return new FleetBattleFormationEntity
        {
            FleetId = fleetId,
            Name = name,
            Position = position,
            IsDefault = isDefault,
            Version = 1,
        };
    }

    private static FleetBattleSquadronEntity NewSquadron(string name, short position, BattleReferenceCodes codes, IReadOnlyCollection<long> shipIds)
    {
        return new FleetBattleSquadronEntity
        {
            Name = name,
            Position = position,
            BehaviorCode = codes.DefaultBehaviorCode,
            TargetRuleCode = codes.DefaultTargetRuleCode,
            DeployX = DefaultDeploy,
            DeployY = DefaultDeploy,
            ShipIds = [.. shipIds.Select(shipId => new FleetBattleSquadronShipEntity { ShipId = shipId })],
        };
    }

    private static short NextPosition(IReadOnlyCollection<FleetBattleFormationEntity> formations) =>
        (short)(formations.Count == 0 ? 1 : formations.Max(entry => entry.Position) + 1);

    private static bool IsInStep(IReadOnlyList<FleetBattleFormationEntity> formations, IReadOnlyCollection<long> shipIds)
    {
        if (formations.Count == 0 || formations.Count(entry => entry.IsDefault) != 1)
        {
            return false;
        }

        return formations.All(formation =>
            formation.SquadronIds.Count > 0
            && (shipIds.Count == 0 || formation.SquadronIds.All(squadron => squadron.ShipIds.Count > 0))
            && formation.SquadronIds.Sum(squadron => squadron.ShipIds.Count) == shipIds.Count
            && formation.SquadronIds.SelectMany(squadron => squadron.ShipIds).Select(entry => entry.ShipId).ToHashSet().SetEquals(shipIds));
    }

    private static BattleFormationDto ToDto(FleetBattleFormationEntity formation) =>
        new(
            formation.Id,
            formation.Name,
            formation.IsDefault,
            formation.Version,
            [
                .. formation.SquadronIds
                    .OrderBy(squadron => squadron.Position)
                    .Select(squadron => new BattleSquadronDto(
                        squadron.Id,
                        squadron.Name,
                        squadron.BehaviorCode,
                        squadron.TargetRuleCode,
                        squadron.DeployX,
                        squadron.DeployY,
                        [.. squadron.ShipIds.Select(entry => entry.ShipId).Order()],
                        [
                            .. squadron.HoldShareIds
                                .OrderBy(share => share.CargoKind, StringComparer.Ordinal)
                                .ThenBy(share => share.PartTypeId)
                                .Select(share => new BattleHoldShareDto(share.CargoKind, share.PartTypeId, share.Share)),
                        ])),
            ]);

    private static void AddSquadrons(FleetBattleFormationEntity formation, IReadOnlyList<BattleSquadronInput> squadrons)
    {
        for (int i = 0; i < squadrons.Count; i++)
        {
            BattleSquadronInput input = squadrons[i];
            formation.SquadronIds.Add(new FleetBattleSquadronEntity
            {
                Name = input.Name!,
                Position = (short)(i + 1),
                BehaviorCode = input.BehaviorCode!,
                TargetRuleCode = input.TargetRuleCode!,
                DeployX = input.DeployX,
                DeployY = input.DeployY,
                ShipIds = [.. (input.ShipIds ?? []).Select(shipId => new FleetBattleSquadronShipEntity { FormationId = formation.Id, ShipId = shipId })],
                HoldShareIds = [.. (input.HoldShares ?? []).Select(share => new FleetBattleHoldShareEntity { CargoKind = share.Kind, PartTypeId = share.PartTypeId, Share = share.Share })],
            });
        }
    }

    /// <summary>
    /// Copies the squadrons of a formation of the same fleet: the ships are the same, so the sets are copied as they are.
    /// </summary>
    private static void CopySquadrons(FleetBattleFormationEntity from, FleetBattleFormationEntity to, IReadOnlySet<long> shipIds)
    {
        foreach (FleetBattleSquadronEntity squadron in from.SquadronIds.OrderBy(entry => entry.Position))
        {
            to.SquadronIds.Add(new FleetBattleSquadronEntity
            {
                Name = squadron.Name,
                Position = squadron.Position,
                BehaviorCode = squadron.BehaviorCode,
                TargetRuleCode = squadron.TargetRuleCode,
                DeployX = squadron.DeployX,
                DeployY = squadron.DeployY,
                ShipIds = [.. squadron.ShipIds.Where(entry => shipIds.Contains(entry.ShipId)).Select(entry => new FleetBattleSquadronShipEntity { ShipId = entry.ShipId })],
                HoldShareIds = [.. squadron.HoldShareIds.Select(share => new FleetBattleHoldShareEntity { CargoKind = share.CargoKind, PartTypeId = share.PartTypeId, Share = share.Share })],
            });
        }
    }

    /// <summary>
    /// Copies a formation of another fleet by matching the projects of the ships: every ship of the receiving
    /// fleet goes to the first squadron that still has an unmatched ship of its project; a ship that matches
    /// none goes to the first squadron; a squadron that stays empty is dropped (one stays).
    /// </summary>
    private static void MatchSquadrons(
        FleetBattleFormationEntity from,
        FleetBattleFormationEntity to,
        IReadOnlyList<long> targetShipIds,
        IReadOnlyDictionary<long, long> designOf)
    {
        List<FleetBattleSquadronEntity> ordered = [.. from.SquadronIds.OrderBy(entry => entry.Position)];
        List<Dictionary<long, int>> wanted = [.. ordered.Select(squadron => squadron.ShipIds
            .GroupBy(entry => designOf.GetValueOrDefault(entry.ShipId))
            .ToDictionary(group => group.Key, group => group.Count()))];
        List<List<long>> assigned = [.. ordered.Select(_ => new List<long>())];

        foreach (long shipId in targetShipIds)
        {
            long design = designOf.GetValueOrDefault(shipId);
            int index = wanted.FindIndex(counts => counts.GetValueOrDefault(design) > 0);

            if (index < 0)
            {
                index = 0;
            }
            else
            {
                wanted[index][design]--;
            }

            assigned[index].Add(shipId);
        }

        short position = 1;

        for (int i = 0; i < ordered.Count; i++)
        {
            if (assigned[i].Count == 0 && (targetShipIds.Count > 0 || i > 0))
            {
                continue;
            }

            FleetBattleSquadronEntity squadron = ordered[i];
            to.SquadronIds.Add(new FleetBattleSquadronEntity
            {
                Name = squadron.Name,
                Position = position++,
                BehaviorCode = squadron.BehaviorCode,
                TargetRuleCode = squadron.TargetRuleCode,
                DeployX = squadron.DeployX,
                DeployY = squadron.DeployY,
                ShipIds = [.. assigned[i].Select(shipId => new FleetBattleSquadronShipEntity { ShipId = shipId })],
                HoldShareIds = [.. squadron.HoldShareIds.Select(share => new FleetBattleHoldShareEntity { CargoKind = share.CargoKind, PartTypeId = share.PartTypeId, Share = share.Share })],
            });
        }
    }

    private int FormationMax() => ReadLimit(FormationMaxKey);

    private int SquadronMax() => ReadLimit(SquadronMaxKey);

    private int ReadLimit(string key)
    {
        long value = _config.GetInt64(key, 0);

        return value > 0
            ? (int)value
            : throw new InvalidOperationException("The setting " + key + " is missing: the battles seed it at the start.");
    }

    private async Task<FleetEntity> LoadOwnedFleetAsync(string playerId, long fleetId, CancellationToken cancellationToken) =>
        await _dbContext.Fleets.AsNoTracking()
            .SingleOrDefaultAsync(fleet => fleet.Id == fleetId && fleet.PlayerId == playerId, cancellationToken)
            .ConfigureAwait(false)
        ?? throw new GameException(FleetErrorCodes.FleetUnknown, "The fleet does not exist.");

    /// <summary>
    /// Locks the player, loads the fleet and refuses the change while the fleet is in a battle.
    /// </summary>
    private async Task<FleetEntity> LockedFleetAsync(string playerId, long fleetId, CancellationToken cancellationToken)
    {
        await FleetLocks.LockPlayerAsync(_dbContext, playerId, cancellationToken).ConfigureAwait(false);
        FleetEntity fleet = await LoadOwnedFleetAsync(playerId, fleetId, cancellationToken).ConfigureAwait(false);

        if (string.Equals(fleet.StateCode, FleetStates.InCombat, StringComparison.Ordinal))
        {
            throw new GameException(FleetErrorCodes.FleetInCombat, "The fleet is in a battle.");
        }

        return fleet;
    }

    private Task<List<long>> FleetShipIdsAsync(long fleetId, CancellationToken cancellationToken) =>
        _dbContext.FleetShips.AsNoTracking()
            .Where(entry => entry.FleetId == fleetId)
            .OrderBy(entry => entry.Position)
            .Select(entry => entry.ShipId)
            .ToListAsync(cancellationToken);

    private Task<List<FleetBattleFormationEntity>> LoadFormationsAsync(long fleetId, bool tracked, CancellationToken cancellationToken)
    {
        IQueryable<FleetBattleFormationEntity> query = _dbContext.BattleFormations
            .Where(entry => entry.FleetId == fleetId)
            .Include(entry => entry.SquadronIds).ThenInclude(squadron => squadron.ShipIds)
            .Include(entry => entry.SquadronIds).ThenInclude(squadron => squadron.HoldShareIds)
            .AsSplitQuery()
            .OrderBy(entry => entry.Position);

        return (tracked ? query : query.AsNoTracking()).ToListAsync(cancellationToken);
    }

    private async Task<FleetBattleFormationEntity> LoadOwnFormationAsync(long fleetId, long formationId, CancellationToken cancellationToken) =>
        (await LoadFormationsAsync(fleetId, tracked: true, cancellationToken).ConfigureAwait(false))
            .SingleOrDefault(entry => entry.Id == formationId)
        ?? throw new GameException(FleetErrorCodes.FormationUnknown, "The formation does not exist.");

    private async Task<Dictionary<long, long>> DesignsAsync(IEnumerable<long> shipIds, CancellationToken cancellationToken)
    {
        long[] ids = [.. shipIds.Distinct()];

        return await _dbContext.Ships.AsNoTracking()
            .Where(ship => ids.Contains(ship.Id))
            .ToDictionaryAsync(ship => ship.Id, ship => ship.ShipDesignId, cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<BattleFormationsViewDto> ViewAsync(long fleetId, CancellationToken cancellationToken)
    {
        List<FleetBattleFormationEntity> formations = await LoadFormationsAsync(fleetId, tracked: false, cancellationToken).ConfigureAwait(false);

        return await WithReferencesAsync(fleetId, [.. formations.Select(ToDto)], cancellationToken).ConfigureAwait(false);
    }

    private async Task<BattleFormationsViewDto> WithReferencesAsync(
        long fleetId,
        IReadOnlyList<BattleFormationDto> formations,
        CancellationToken cancellationToken)
    {
        BattleReferenceCodes codes = await _references.GetAsync(cancellationToken).ConfigureAwait(false);

        return new BattleFormationsViewDto(
            fleetId,
            FormationMax(),
            SquadronMax(),
            formations,
            [.. codes.Behaviors.Select(item => new BattleReferenceItemDto(item.Code, item.NameKey))],
            [.. codes.TargetRules.Select(item => new BattleReferenceItemDto(item.Code, item.NameKey))]);
    }

    /// <summary>
    /// Runs a change that saves its own rows. A caller that already holds the fleet unit keeps its transaction;
    /// any other caller gets the context joined to the transaction of the request for the time of the change.
    /// </summary>
    private async Task InTransactionAsync(Func<Task> change, CancellationToken cancellationToken)
    {
        bool enlisted = _dbContext.Database.CurrentTransaction is null && _session.CurrentTransaction is not null;

        if (enlisted)
        {
            await _dbContext.Database.UseTransactionAsync(_session.CurrentTransaction, cancellationToken).ConfigureAwait(false);
        }

        try
        {
            await change().ConfigureAwait(false);
        }
        finally
        {
            if (enlisted)
            {
                await _dbContext.Database.UseTransactionAsync(null, CancellationToken.None).ConfigureAwait(false);
            }
        }
    }
}
