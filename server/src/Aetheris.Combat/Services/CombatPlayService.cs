using System.Text.Json;
using Aetheris.Combat.Api;
using Aetheris.Combat.Data;
using Aetheris.Combat.Data.Entities;
using Aetheris.Combat.Engine;
using Aetheris.Core.Errors;
using Aetheris.Core.Time;
using Aetheris.Fleet;
using Aetheris.Fleet.Api;
using Microsoft.EntityFrameworkCore;
using CombatSettings = Aetheris.Combat.Configuration.CombatSettings;

namespace Aetheris.Combat.Services;

/// <summary>
/// What the players do in a battle (task 00065): they read it, give the orders of a cycle, say they are
/// ready, switch the formation of a fleet in the deployment, split the hold and the squadrons, and read a
/// segment. Every answer is the view of the own side: the check of what a side sees is in
/// <see cref="BattleViewBuilder"/>, not in the client.
/// </summary>
public sealed class CombatPlayService
{
    private readonly CombatDbContext _dbContext;
    private readonly CombatUnitOfWork _unitOfWork;
    private readonly BattleSetupService _setup;
    private readonly BattleStateStore _states;
    private readonly CombatCycleService _cycles;
    private readonly IFleetModule _fleets;
    private readonly IGameClock _clock;

    /// <summary>
    /// Initializes a new instance of the <see cref="CombatPlayService"/> class.
    /// </summary>
    /// <param name="dbContext">The combat context.</param>
    /// <param name="unitOfWork">The unit of the transaction.</param>
    /// <param name="setup">The builder of the state of a battle.</param>
    /// <param name="states">The kept states of the cycles.</param>
    /// <param name="cycles">The life of a battle.</param>
    /// <param name="fleets">The fleet contract.</param>
    /// <param name="clock">The game clock.</param>
    public CombatPlayService(
        CombatDbContext dbContext,
        CombatUnitOfWork unitOfWork,
        BattleSetupService setup,
        BattleStateStore states,
        CombatCycleService cycles,
        IFleetModule fleets,
        IGameClock clock)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(states);
        ArgumentNullException.ThrowIfNull(cycles);
        ArgumentNullException.ThrowIfNull(fleets);
        ArgumentNullException.ThrowIfNull(clock);

        _dbContext = dbContext;
        _unitOfWork = unitOfWork;
        _setup = setup;
        _states = states;
        _cycles = cycles;
        _fleets = fleets;
        _clock = clock;
    }

    /// <summary>
    /// Lists the battles the player has a fleet in, in one query.
    /// </summary>
    /// <param name="playerId">The player.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The battles that are not over.</returns>
    public async Task<IReadOnlyList<ActiveBattleDto>> ListActiveAsync(string playerId, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(playerId);

        var rows = await (
                from link in _dbContext.CombatFleets.AsNoTracking()
                join battle in _dbContext.Battles.AsNoTracking() on link.BattleId equals battle.Id
                where link.PlayerId == playerId && link.LeftCycle == null && battle.State == BattleStates.Active
                orderby battle.Id, link.FleetId
                select new { battle.Id, battle.Phase, battle.Cycle, battle.PhaseEndsAt, battle.SectorId, link.FleetId })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return
        [
            .. rows.GroupBy(row => row.Id).Select(group =>
            {
                var first = group.First();

                return new ActiveBattleDto(first.Id, first.Phase, first.Cycle, first.PhaseEndsAt, checked((int)first.SectorId), [.. group.Select(row => row.FleetId)]);
            }),
        ];
    }

    /// <summary>
    /// Reads a battle as the side of the player sees it.
    /// </summary>
    /// <param name="playerId">The player.</param>
    /// <param name="battleId">The battle.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The view of the side.</returns>
    public async Task<BattleViewDto> GetAsync(string playerId, long battleId, CancellationToken cancellationToken)
    {
        Seat seat = await SeatAsync(playerId, battleId, tracked: false, cancellationToken).ConfigureAwait(false);

        return await ViewAsync(seat, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Takes the orders of the squadrons of the player for the cycle. An order that comes again for a
    /// squadron replaces the one before it.
    /// </summary>
    /// <param name="playerId">The player.</param>
    /// <param name="battleId">The battle.</param>
    /// <param name="orders">The orders.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The view of the side.</returns>
    public Task<BattleViewDto> OrdersAsync(
        string playerId,
        long battleId,
        IReadOnlyList<CombatOrderDocument> orders,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(playerId);
        ArgumentNullException.ThrowIfNull(orders);

        return _unitOfWork.RunAsync(
            async () =>
            {
                Seat seat = await LockedSeatAsync(playerId, battleId, cancellationToken).ConfigureAwait(false);
                EnsurePhase(seat.Battle, BattlePhases.Deploy, BattlePhases.Orders);

                CombatSettings settings = _setup.Settings();
                DateTimeOffset now = _clock.GameNow;

                if (seat.Fleets.Any(entry => entry.LastOrderAt is { } last && (now - last).TotalSeconds < settings.OrderIntervalSeconds))
                {
                    throw new GameException(CombatErrorCodes.OrderTooSoon, "The player gives orders more often than the settings allow.");
                }

                BattleState state = await _states.ReadAsync(battleId, seat.Battle.Cycle, cancellationToken).ConfigureAwait(false)
                    ?? throw new InvalidOperationException("The battle has no state for its cycle.");
                BattleBookkeeping book = await BookAsync(seat, cancellationToken).ConfigureAwait(false);
                IReadOnlySet<long> seen = BattleViewBuilder.EnemiesSeenBy(state, checked((int)seat.Fleets[0].SideId), settings.ToEngine());
                DeploymentZone zone = await SeatZoneAsync(battleId, seat.Fleets[0].SideId, seat.Fleets[0].FleetId, cancellationToken).ConfigureAwait(false);
                IReadOnlySet<long> own = book.Squadrons.Select(entry => entry.Id).ToHashSet();

                foreach (CombatOrderDocument order in orders)
                {
                    OrderValidator.Validate(order, own, seat.Battle.Phase, settings, zone, state.Field, seen, book.BehaviorCodes, book.RuleCodes);
                }

                foreach (CombatOrderDocument order in orders)
                {
                    await WriteOrderAsync(seat, book, order, now, cancellationToken).ConfigureAwait(false);
                }

                foreach (CombatFleetEntity fleet in seat.Fleets)
                {
                    fleet.LastOrderAt = now;
                }

                await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

                return await ViewAsync(seat, cancellationToken).ConfigureAwait(false);
            },
            cancellationToken);
    }

    /// <summary>
    /// Says that the player's fleets are ready, or not ready. When every fleet of the battle is ready the
    /// phase ends at once.
    /// </summary>
    /// <param name="playerId">The player.</param>
    /// <param name="battleId">The battle.</param>
    /// <param name="ready">Whether the player is ready.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The view of the side.</returns>
    public Task<BattleViewDto> ReadyAsync(string playerId, long battleId, bool ready, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(playerId);

        return _unitOfWork.RunAsync(
            async () =>
            {
                Seat seat = await LockedSeatAsync(playerId, battleId, cancellationToken).ConfigureAwait(false);
                EnsurePhase(seat.Battle, BattlePhases.Deploy, BattlePhases.Orders);

                foreach (CombatFleetEntity fleet in seat.Fleets)
                {
                    fleet.Ready = ready;
                }

                await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

                bool everyone = !await _dbContext.CombatFleets
                    .AnyAsync(
                        entry => entry.BattleId == battleId && entry.LeftCycle == null && entry.EnteredCycle <= seat.Battle.Cycle && !entry.Ready,
                        cancellationToken)
                    .ConfigureAwait(false);

                if (ready && everyone)
                {
                    await _cycles.EndNowAsync(battleId, cancellationToken).ConfigureAwait(false);
                    _dbContext.ChangeTracker.Clear();
                    seat = await SeatAsync(playerId, battleId, tracked: false, cancellationToken).ConfigureAwait(false);
                }

                return await ViewAsync(seat, cancellationToken).ConfigureAwait(false);
            },
            cancellationToken);
    }

    /// <summary>
    /// Switches a fleet to another of its battle formations. It is possible only in the deployment: the
    /// squadrons, their places and the orders written by hand are taken from the formation again.
    /// </summary>
    /// <param name="playerId">The player.</param>
    /// <param name="battleId">The battle.</param>
    /// <param name="fleetId">The fleet.</param>
    /// <param name="formationId">The formation.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The view of the side.</returns>
    public Task<BattleViewDto> SwitchFormationAsync(
        string playerId,
        long battleId,
        long fleetId,
        long formationId,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(playerId);

        return _unitOfWork.RunAsync(
            async () =>
            {
                Seat seat = await LockedSeatAsync(playerId, battleId, cancellationToken).ConfigureAwait(false);
                EnsurePhase(seat.Battle, BattlePhases.Deploy);
                CombatFleetEntity fleet = seat.Fleets.SingleOrDefault(entry => entry.FleetId == fleetId)
                    ?? throw new GameException(CombatErrorCodes.NotParticipant, "The fleet is not a fleet of the player in this battle.");

                IReadOnlyList<BattleFormationDto> formations = await _fleets.GetBattleFormationsAsync(fleetId, cancellationToken).ConfigureAwait(false);

                if (formations.All(entry => entry.Id != formationId))
                {
                    throw new GameException(CombatErrorCodes.OrderInvalid, "The fleet has no such formation.");
                }

                List<long> old = await _dbContext.Squadrons.AsNoTracking()
                    .Where(entry => entry.BattleId == battleId && entry.FleetId == fleetId)
                    .Select(entry => entry.Id)
                    .ToListAsync(cancellationToken)
                    .ConfigureAwait(false);
                await _dbContext.Orders.Where(entry => entry.BattleId == battleId && old.Contains(entry.SquadronId)).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
                AppliedFormation applied = await _setup.ApplyFormationAsync(seat.Battle, fleet, formationId, cancellationToken).ConfigureAwait(false);

                // A formation that names shares of the common hold brings its own split of the rounds and the drones.
                if (applied.Plan.Any(entry => entry.HoldShares.Count > 0))
                {
                    await ApplyHoldPlanAsync(seat.Battle, fleetId, applied, cancellationToken).ConfigureAwait(false);
                }

                return await ViewAsync(seat, cancellationToken).ConfigureAwait(false);
            },
            cancellationToken);
    }

    /// <summary>
    /// Saves the squadrons of a fleet as they stand in the battle as one of the battle formations of that
    /// fleet, so the arrangement made under fire is the one the fleet starts the next battle with.
    /// </summary>
    /// <param name="playerId">The player.</param>
    /// <param name="battleId">The battle.</param>
    /// <param name="fleetId">The fleet.</param>
    /// <param name="formationId">The formation that is overwritten.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The view of the side.</returns>
    public Task<BattleViewDto> SaveFormationAsync(
        string playerId,
        long battleId,
        long fleetId,
        long formationId,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(playerId);

        return _unitOfWork.RunAsync(
            async () =>
            {
                Seat seat = await LockedSeatAsync(playerId, battleId, cancellationToken).ConfigureAwait(false);
                EnsurePhase(seat.Battle, BattlePhases.Deploy, BattlePhases.Orders);

                if (seat.Fleets.All(entry => entry.FleetId != fleetId))
                {
                    throw new GameException(CombatErrorCodes.NotParticipant, "The fleet is not a fleet of the player in this battle.");
                }

                List<CombatSquadronEntity> squadrons = await _dbContext.Squadrons.AsNoTracking()
                    .Where(entry => entry.BattleId == battleId && entry.FleetId == fleetId)
                    .OrderBy(entry => entry.Id)
                    .ToListAsync(cancellationToken)
                    .ConfigureAwait(false);
                string name = (await _fleets.GetBattleFormationsAsync(fleetId, cancellationToken).ConfigureAwait(false))
                    .FirstOrDefault(entry => entry.Id == formationId)?.Name
                    ?? throw new GameException(CombatErrorCodes.OrderInvalid, "The fleet has no such formation.");

                await _fleets.SaveBattleFormationAsync(
                    fleetId,
                    formationId,
                    new SaveBattleFormationInput(
                        name,
                        [
                            .. squadrons.Select(squadron => new BattleSquadronInput(
                                squadron.Name,
                                squadron.BehaviorCode,
                                squadron.TargetRuleCode,
                                squadron.DeployX,
                                squadron.DeployY,
                                [.. squadron.ShipIds.Order()],
                                [])),
                        ]),
                    cancellationToken).ConfigureAwait(false);

                return await ViewAsync(seat, cancellationToken).ConfigureAwait(false);
            },
            cancellationToken);
    }

    /// <summary>
    /// Splits the rounds and the drones of a fleet over its ships by hand, in the deployment. A kind of
    /// stock that the request names is replaced for the whole fleet; a kind it does not name stays as it is. A
    /// ship cannot get more than the fleet carries, the drones only go to carriers, and the drones of a ship
    /// must fit its hold.
    /// </summary>
    /// <param name="playerId">The player.</param>
    /// <param name="battleId">The battle.</param>
    /// <param name="fleetId">The fleet.</param>
    /// <param name="ships">What every ship gets.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The view of the side.</returns>
    public Task<BattleViewDto> SplitHoldAsync(
        string playerId,
        long battleId,
        long fleetId,
        IReadOnlyDictionary<long, IReadOnlyList<CombatHoldItem>> ships,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(playerId);
        ArgumentNullException.ThrowIfNull(ships);

        return _unitOfWork.RunAsync(
            async () =>
            {
                Seat seat = await LockedSeatAsync(playerId, battleId, cancellationToken).ConfigureAwait(false);
                EnsurePhase(seat.Battle, BattlePhases.Deploy);

                if (seat.Fleets.All(entry => entry.FleetId != fleetId))
                {
                    throw new GameException(CombatErrorCodes.NotParticipant, "The fleet is not a fleet of the player in this battle.");
                }

                HashSet<long> members = [.. (await _dbContext.Squadrons.AsNoTracking()
                    .Where(entry => entry.BattleId == battleId && entry.FleetId == fleetId)
                    .ToListAsync(cancellationToken)
                    .ConfigureAwait(false)).SelectMany(entry => entry.ShipIds)];
                List<CombatHoldItem> items = [.. ships.Values.SelectMany(entry => entry)];

                if (ships.Keys.Any(shipId => !members.Contains(shipId))
                    || items.Any(item => item.Quantity < 0 || (item.Kind != HoldKinds.Ammo && item.Kind != HoldKinds.Drone)))
                {
                    throw new GameException(CombatErrorCodes.HoldOverCapacity, "A ship is not a ship of the fleet, a count is negative or a kind of stock is unknown.");
                }

                long[] shipIds = [.. members];
                HashSet<string> kinds = [.. items.Select(item => item.Kind)];
                List<CombatShipHoldEntity> current = await _dbContext.ShipHolds
                    .Where(entry => entry.BattleId == battleId && shipIds.Contains(entry.ShipId))
                    .ToListAsync(cancellationToken)
                    .ConfigureAwait(false);
                List<CombatShipHoldEntity> replaced = [.. current.Where(entry => kinds.Contains(entry.Kind))];
                Dictionary<(string, int), long> total = replaced
                    .GroupBy(entry => (entry.Kind, entry.PartTypeId))
                    .ToDictionary(group => group.Key, group => group.Sum(entry => entry.Quantity));
                Dictionary<(string, int), long> wanted = items
                    .GroupBy(item => (item.Kind, item.PartTypeId))
                    .ToDictionary(group => group.Key, group => group.Sum(item => item.Quantity));

                if (wanted.Any(entry => entry.Value > total.GetValueOrDefault(entry.Key)))
                {
                    throw new GameException(CombatErrorCodes.HoldOverCapacity, "The ships get more than the fleet carries.");
                }

                BattleState state = await _states.ReadAsync(battleId, seat.Battle.Cycle, cancellationToken).ConfigureAwait(false)
                    ?? throw new InvalidOperationException("The battle has no state for its cycle.");
                await CheckDronesAsync(fleetId, ships, state, cancellationToken).ConfigureAwait(false);

                _dbContext.ShipHolds.RemoveRange(replaced);

                foreach ((long shipId, IReadOnlyList<CombatHoldItem> given) in ships)
                {
                    foreach (CombatHoldItem item in given.Where(entry => entry.Quantity > 0))
                    {
                        _dbContext.ShipHolds.Add(new CombatShipHoldEntity { BattleId = battleId, ShipId = shipId, Kind = item.Kind, PartTypeId = item.PartTypeId, Quantity = item.Quantity });
                    }
                }

                await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

                // The ships carry what the hold now says, in the state kept for the cycle.
                List<CombatShipHoldEntity> after = await _dbContext.ShipHolds.AsNoTracking()
                    .Where(entry => entry.BattleId == battleId && shipIds.Contains(entry.ShipId))
                    .ToListAsync(cancellationToken)
                    .ConfigureAwait(false);
                IReadOnlyList<ShipState> changed = BattleSetupService.WithHolds([.. state.Ships.Where(ship => members.Contains(ship.ShipId))], after);
                Dictionary<long, ShipState> byId = changed.ToDictionary(ship => ship.ShipId);

                await _states.WriteAsync(
                    battleId,
                    seat.Battle.Cycle,
                    state with { Ships = [.. state.Ships.Select(ship => byId.GetValueOrDefault(ship.ShipId, ship))] },
                    cancellationToken).ConfigureAwait(false);
                await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

                return await ViewAsync(seat, cancellationToken).ConfigureAwait(false);
            },
            cancellationToken);
    }

    /// <summary>
    /// Checks the drones a ship is given: only a carrier can hold them, and their mass must fit the hold of the ship.
    /// </summary>
    private async Task CheckDronesAsync(
        long fleetId,
        IReadOnlyDictionary<long, IReadOnlyList<CombatHoldItem>> ships,
        BattleState state,
        CancellationToken cancellationToken)
    {
        if (!ships.Values.SelectMany(entry => entry).Any(item => item.Kind == HoldKinds.Drone && item.Quantity > 0))
        {
            return;
        }

        IReadOnlyDictionary<int, decimal> weights = await _setup.ReadDroneWeightsAsync(cancellationToken).ConfigureAwait(false);
        BattleHoldDto hold = await _fleets.GetBattleHoldAsync(fleetId, cancellationToken).ConfigureAwait(false);
        Dictionary<long, long> capacity = hold.Ships.ToDictionary(entry => entry.ShipId, entry => entry.Capacity);
        Dictionary<long, ShipState> byShip = state.Ships.ToDictionary(ship => ship.ShipId);

        foreach ((long shipId, IReadOnlyList<CombatHoldItem> given) in ships)
        {
            List<CombatHoldItem> drones = [.. given.Where(item => item.Kind == HoldKinds.Drone && item.Quantity > 0)];

            if (drones.Count == 0)
            {
                continue;
            }

            if (drones.Any(item => !weights.ContainsKey(item.PartTypeId)) || !byShip.TryGetValue(shipId, out ShipState? ship) || !ship.IsCarrier)
            {
                throw new GameException(CombatErrorCodes.HoldOverCapacity, "A drone goes only to a carrier, and only a drone is a drone.");
            }

            decimal mass = drones.Sum(item => item.Quantity * weights[item.PartTypeId]);

            if (mass > capacity.GetValueOrDefault(shipId))
            {
                throw new GameException(CombatErrorCodes.HoldOverCapacity, "The drones are heavier than the hold of the ship takes.");
            }
        }
    }

    /// <summary>
    /// Splits a squadron or merges two squadrons of the same fleet, in the deployment or in the orders.
    /// </summary>
    /// <param name="playerId">The player.</param>
    /// <param name="battleId">The battle.</param>
    /// <param name="action"><c>split</c> or <c>merge</c>.</param>
    /// <param name="squadronId">The squadron.</param>
    /// <param name="shipIds">For a split: the ships that leave the squadron.</param>
    /// <param name="targetSquadronId">For a merge: the squadron that takes the ships.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The view of the side.</returns>
    public Task<BattleViewDto> SquadronsAsync(
        string playerId,
        long battleId,
        string action,
        long squadronId,
        IReadOnlyList<long>? shipIds,
        long? targetSquadronId,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(playerId);

        return _unitOfWork.RunAsync(
            async () =>
            {
                Seat seat = await LockedSeatAsync(playerId, battleId, cancellationToken).ConfigureAwait(false);
                EnsurePhase(seat.Battle, BattlePhases.Deploy, BattlePhases.Orders);
                BattleBookkeeping book = await BookAsync(seat, cancellationToken).ConfigureAwait(false);
                CombatSquadronEntity source = book.Squadrons.SingleOrDefault(entry => entry.Id == squadronId)
                    ?? throw new GameException(CombatErrorCodes.SquadronInvalid, "The squadron is not a squadron of the player in this battle.");

                if (action == "split")
                {
                    long[] leaving = [.. (shipIds ?? []).Distinct()];

                    if (leaving.Length == 0 || leaving.Length >= source.ShipIds.Length || leaving.Any(id => !source.ShipIds.Contains(id)))
                    {
                        throw new GameException(CombatErrorCodes.SquadronInvalid, "A split takes some of the ships, not none and not all.");
                    }

                    source.ShipIds = [.. source.ShipIds.Where(id => !leaving.Contains(id))];
                    _dbContext.Squadrons.Add(new CombatSquadronEntity
                    {
                        BattleId = battleId,
                        SideId = source.SideId,
                        FleetId = source.FleetId,
                        Name = source.Name,
                        BehaviorCode = source.BehaviorCode,
                        TargetRuleCode = source.TargetRuleCode,
                        DeployX = source.DeployX,
                        DeployY = source.DeployY,
                        ShipIds = leaving,
                    });
                }
                else if (action == "merge")
                {
                    CombatSquadronEntity target = book.Squadrons.SingleOrDefault(entry => entry.Id == targetSquadronId && entry.Id != squadronId && entry.SideId == source.SideId)
                        ?? throw new GameException(CombatErrorCodes.SquadronInvalid, "A merge needs another squadron of the same side.");

                    target.ShipIds = [.. target.ShipIds, .. source.ShipIds];
                    _dbContext.Squadrons.Remove(source);
                    await _dbContext.Orders.Where(entry => entry.BattleId == battleId && entry.SquadronId == squadronId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    throw new GameException(CombatErrorCodes.SquadronInvalid, "The action is a split or a merge.");
                }

                await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

                return await ViewAsync(seat, cancellationToken).ConfigureAwait(false);
            },
            cancellationToken);
    }

    /// <summary>
    /// Reads what a counted segment did, as the side of the player may read it.
    /// </summary>
    /// <param name="playerId">The player.</param>
    /// <param name="battleId">The battle.</param>
    /// <param name="cycle">The cycle of the segment.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The segment.</returns>
    public async Task<BattleSegmentDto> SegmentAsync(string playerId, long battleId, int cycle, CancellationToken cancellationToken)
    {
        Seat seat = await SeatAsync(playerId, battleId, tracked: false, cancellationToken).ConfigureAwait(false);
        CombatSegmentEntity segment = await _dbContext.Segments.AsNoTracking()
            .SingleOrDefaultAsync(entry => entry.BattleId == battleId && entry.Cycle == cycle, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new GameException(CombatErrorCodes.SegmentUnknown, "The segment of this cycle is not counted yet.");
        BattleState before = await _states.ReadAsync(battleId, cycle, cancellationToken).ConfigureAwait(false)
            ?? throw new GameException(CombatErrorCodes.SegmentUnknown, "The segment of this cycle is not counted yet.");
        BattleState after = await _states.ReadAsync(battleId, cycle + 1, cancellationToken).ConfigureAwait(false)
            ?? throw new GameException(CombatErrorCodes.SegmentUnknown, "The segment of this cycle is not counted yet.");
        IReadOnlyList<SquadronTrack> tracks = JsonSerializer.Deserialize<List<SquadronTrack>>(segment.TracksJson) ?? [];
        IReadOnlyList<BattleLogEntry> log = JsonSerializer.Deserialize<List<BattleLogEntry>>(segment.LogJson) ?? [];

        return BattleViewBuilder.BuildSegment(
            checked((int)seat.Fleets[0].SideId),
            before,
            after,
            tracks,
            log,
            segment.Outcome,
            cycle,
            _setup.Settings().ToEngine());
    }

    private static void EnsurePhase(CombatBattleEntity battle, params string[] phases)
    {
        if (battle.State != BattleStates.Active || !phases.Contains(battle.Phase, StringComparer.Ordinal))
        {
            throw new GameException(CombatErrorCodes.PhaseInvalid, "The action is not allowed in the phase the battle is in.");
        }
    }

    private async Task WriteOrderAsync(
        Seat seat,
        BattleBookkeeping book,
        CombatOrderDocument order,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        CombatOrderEntity? kept = await _dbContext.Orders
            .SingleOrDefaultAsync(
                entry => entry.BattleId == seat.Battle.Id && entry.Cycle == seat.Battle.Cycle && entry.SquadronId == order.SquadronId,
                cancellationToken)
            .ConfigureAwait(false);
        string json = JsonSerializer.Serialize(order);

        if (kept is null)
        {
            _dbContext.Orders.Add(new CombatOrderEntity
            {
                BattleId = seat.Battle.Id,
                Cycle = seat.Battle.Cycle,
                SquadronId = order.SquadronId,
                OrderJson = json,
                CreatedAt = now,
                PlayerId = seat.PlayerId,
            });
        }
        else
        {
            kept.OrderJson = json;
            kept.CreatedAt = now;
        }

        if (seat.Battle.Phase == BattlePhases.Deploy)
        {
            CombatSquadronEntity squadron = book.Squadrons.Single(entry => entry.Id == order.SquadronId);
            squadron.DeployX = order.DeployX ?? squadron.DeployX;
            squadron.DeployY = order.DeployY ?? squadron.DeployY;
        }
    }

    private async Task<Seat> LockedSeatAsync(string playerId, long battleId, CancellationToken cancellationToken)
    {
        if (await _cycles.LockAsync(battleId, cancellationToken).ConfigureAwait(false) is null)
        {
            throw new GameException(CombatErrorCodes.Unknown, "The battle does not exist.");
        }

        _dbContext.ChangeTracker.Clear();

        return await SeatAsync(playerId, battleId, tracked: true, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Seat> SeatAsync(string playerId, long battleId, bool tracked, CancellationToken cancellationToken)
    {
        IQueryable<CombatBattleEntity> battles = _dbContext.Battles.Where(entry => entry.Id == battleId);
        CombatBattleEntity battle = await (tracked ? battles : battles.AsNoTracking()).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false)
            ?? throw new GameException(CombatErrorCodes.Unknown, "The battle does not exist.");
        IQueryable<CombatFleetEntity> own = _dbContext.CombatFleets.Where(entry => entry.BattleId == battleId && entry.PlayerId == playerId);
        List<CombatFleetEntity> fleets = await (tracked ? own : own.AsNoTracking()).OrderBy(entry => entry.Id).ToListAsync(cancellationToken).ConfigureAwait(false);

        if (fleets.Count == 0)
        {
            throw new GameException(CombatErrorCodes.NotParticipant, "The player has no fleet in this battle.");
        }

        return new Seat(playerId, battle, fleets);
    }

    /// <summary>The squadrons of the player and the codes of the references, with the rows tracked so a change is saved.</summary>
    private async Task<BattleBookkeeping> BookAsync(Seat seat, CancellationToken cancellationToken)
    {
        long[] fleetIds = [.. seat.Fleets.Select(entry => entry.FleetId)];
        List<CombatSquadronEntity> squadrons = await _dbContext.Squadrons
            .Where(entry => entry.BattleId == seat.Battle.Id && fleetIds.Contains(entry.FleetId))
            .OrderBy(entry => entry.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        BattleLogic logic = await _setup.ReadLogicAsync(cancellationToken).ConfigureAwait(false);

        return new BattleBookkeeping(squadrons, logic.Behaviors.Keys.ToHashSet(), logic.TargetRules.Keys.ToHashSet());
    }

    private async Task<BattleViewDto> ViewAsync(Seat seat, CancellationToken cancellationToken)
    {
        CombatBattleEntity battle = await _dbContext.Battles.AsNoTracking().SingleAsync(entry => entry.Id == seat.Battle.Id, cancellationToken).ConfigureAwait(false);
        BattleState state = await _states.ReadAsync(battle.Id, battle.Cycle, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException("The battle has no state for its cycle.");
        long sideId = seat.Fleets[0].SideId;
        long[] fleetIds = [.. seat.Fleets.Select(entry => entry.FleetId)];
        List<CombatSquadronEntity> squadrons = await _dbContext.Squadrons.AsNoTracking()
            .Where(entry => entry.BattleId == battle.Id && fleetIds.Contains(entry.FleetId))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        long[] squadronIds = [.. squadrons.Select(entry => entry.Id)];
        List<CombatOrderEntity> orders = await _dbContext.Orders.AsNoTracking()
            .Where(entry => entry.BattleId == battle.Id && entry.Cycle == battle.Cycle && squadronIds.Contains(entry.SquadronId))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        string role = await _dbContext.Sides.AsNoTracking()
            .Where(entry => entry.Id == sideId)
            .Select(entry => entry.Role)
            .SingleAsync(cancellationToken)
            .ConfigureAwait(false);
        DeploymentZone zone = await SeatZoneAsync(battle.Id, sideId, fleetIds[0], cancellationToken).ConfigureAwait(false);
        bool ready = (await _dbContext.CombatFleets.AsNoTracking()
            .Where(entry => entry.BattleId == battle.Id && entry.PlayerId == seat.PlayerId && entry.LeftCycle == null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false)).All(entry => entry.Ready);

        Dictionary<long, IReadOnlyList<BattleFormationDto>> formations = [];

        foreach (long fleetId in fleetIds)
        {
            formations[fleetId] = await _fleets.GetBattleFormationsAsync(fleetId, cancellationToken).ConfigureAwait(false);
        }

        return BattleViewBuilder.Build(battle, role, checked((int)sideId), zone, state, squadrons, orders, formations, ready, _setup.Settings());
    }

    /// <summary>
    /// Splits the hold of a fleet by the shares of the formation just applied and puts the result into the ships of the kept state.
    /// </summary>
    private async Task ApplyHoldPlanAsync(CombatBattleEntity battle, long fleetId, AppliedFormation applied, CancellationToken cancellationToken)
    {
        BattleState state = await _states.ReadAsync(battle.Id, battle.Cycle, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException("The battle has no state for its cycle.");
        HashSet<long> members = [.. applied.Squadrons.SelectMany(entry => entry.ShipIds)];
        IReadOnlyList<ShipState> fleetShips = [.. state.Ships.Where(ship => members.Contains(ship.ShipId))];
        IReadOnlyList<CombatShipHoldEntity> holds = await _setup.SplitHoldAsync(battle, fleetId, fleetShips, applied.Plan, cancellationToken).ConfigureAwait(false);
        Dictionary<long, ShipState> changed = BattleSetupService.WithHolds(fleetShips, holds).ToDictionary(ship => ship.ShipId);

        await _states.WriteAsync(
            battle.Id,
            battle.Cycle,
            state with { Ships = [.. state.Ships.Select(ship => changed.GetValueOrDefault(ship.ShipId, ship))] },
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// The zone a player deploys in: the edge a reinforcement came from, or the zone of the side.
    /// </summary>
    private async Task<DeploymentZone> SeatZoneAsync(long battleId, long sideId, long fleetId, CancellationToken cancellationToken)
    {
        Dictionary<long, DeploymentZone> entryZones = await _setup.ReadEntryZonesAsync(battleId, cancellationToken).ConfigureAwait(false);

        if (entryZones.TryGetValue(fleetId, out DeploymentZone? entry))
        {
            return entry;
        }

        return (await _setup.ReadZonesAsync(battleId, cancellationToken).ConfigureAwait(false))[sideId];
    }

    private sealed record Seat(string PlayerId, CombatBattleEntity Battle, List<CombatFleetEntity> Fleets);

    private sealed record BattleBookkeeping(
        List<CombatSquadronEntity> Squadrons,
        IReadOnlySet<string> BehaviorCodes,
        IReadOnlySet<string> RuleCodes);
}
