using Aetheris.Core.Time;
using Aetheris.Economy;
using Aetheris.Fleet.Api;
using Aetheris.Fleet.Data;
using Aetheris.Fleet.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Aetheris.Fleet.Services;

/// <summary>
/// Writes the end of a battle into the fleets (task 00066): the destroyed ships are gone with their crews, the
/// survivors keep the hull, the armor and the condition of their parts, the holds are written again, the debris
/// the collectors took goes into their holds, and a fleet without ships is gone.
/// </summary>
/// <remarks>
/// <para>
/// The work runs in the transaction of the end of the battle. The rows of the ships and of the fleets are read in
/// a fixed number of queries, whatever the number of the ships, and written in one save. The fleets of the
/// players that fought are locked in the order of the identifiers of the players, as every command of the fleets
/// does, so two battles that end together do not wait on each other in a circle.
/// </para>
/// <para>
/// A stack of parts is one row with a quantity and one condition. When a battle leaves the copies of a stack in
/// different conditions, the row keeps the first copy and the other conditions get rows of their own.
/// </para>
/// </remarks>
public sealed class BattleResultService
{
    private const int FullCondition = 100;
    private const double Epsilon = 1e-9;

    private readonly FleetDbContext _dbContext;
    private readonly FleetUnitOfWork _unitOfWork;
    private readonly IEconomyModule _economy;
    private readonly IGameClock _clock;
    private readonly FleetHoldService _holds;
    private readonly FleetCargoService _cargo;
    private readonly BattleFormationService _formations;

    /// <summary>
    /// Initializes a new instance of the <see cref="BattleResultService"/> class.
    /// </summary>
    /// <param name="dbContext">The context of the module.</param>
    /// <param name="unitOfWork">The unit of the transaction.</param>
    /// <param name="economy">The economy: the upkeep of the ships.</param>
    /// <param name="clock">The game clock.</param>
    /// <param name="holds">The holds of the ships.</param>
    /// <param name="cargo">The cargo of the fleets.</param>
    /// <param name="formations">The battle formations of the fleets.</param>
    public BattleResultService(
        FleetDbContext dbContext,
        FleetUnitOfWork unitOfWork,
        IEconomyModule economy,
        IGameClock clock,
        FleetHoldService holds,
        FleetCargoService cargo,
        BattleFormationService formations)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(economy);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(holds);
        ArgumentNullException.ThrowIfNull(cargo);
        ArgumentNullException.ThrowIfNull(formations);

        _dbContext = dbContext;
        _unitOfWork = unitOfWork;
        _economy = economy;
        _clock = clock;
        _holds = holds;
        _cargo = cargo;
        _formations = formations;
    }

    /// <summary>
    /// Writes the end of a battle.
    /// </summary>
    /// <param name="result">What is left of the ships, the holds and the salvage.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>What the battle did to every player.</returns>
    public Task<BattleConsequences> ApplyAsync(BattleResult result, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(result);

        return _unitOfWork.RunAsync(() => ApplyCoreAsync(result, cancellationToken), cancellationToken);
    }

    private async Task<BattleConsequences> ApplyCoreAsync(BattleResult result, CancellationToken cancellationToken)
    {
        long[] fleetIds = [.. result.FleetIds.Distinct()];
        string[] players = [.. (await _dbContext.Fleets.AsNoTracking()
                .Where(fleet => fleetIds.Contains(fleet.Id))
                .Select(fleet => fleet.PlayerId)
                .Distinct()
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false))
            .Order(StringComparer.Ordinal)];

        foreach (string playerId in players)
        {
            await FleetLocks.LockPlayerAsync(_dbContext, playerId, cancellationToken).ConfigureAwait(false);
        }

        DateTimeOffset now = _clock.GameNow;

        // The past interval is charged at the rate that still includes the ships that are lost now.
        foreach (string playerId in players)
        {
            await _economy.FixPlayerAsync(playerId, now, cancellationToken).ConfigureAwait(false);
        }

        long[] shipIds = [.. result.Ships.Select(ship => ship.ShipId).Distinct()];
        List<ShipEntity> ships = await _dbContext.Ships
            .Include(ship => ship.ModuleIds)
            .Where(ship => shipIds.Contains(ship.Id))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        Dictionary<long, ShipEntity> shipById = ships.ToDictionary(ship => ship.Id);
        List<FleetEntity> fleets = await _dbContext.Fleets
            .Include(fleet => fleet.ShipIds)
            .Where(fleet => fleetIds.Contains(fleet.Id))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        Dictionary<long, FleetEntity> fleetOfShip = fleets
            .SelectMany(fleet => fleet.ShipIds.Select(entry => (entry.ShipId, Fleet: fleet)))
            .ToDictionary(pair => pair.ShipId, pair => pair.Fleet);

        long[] sourceIds = [.. result.Salvage.Select(entry => entry.SourceShipId).Distinct()];
        Dictionary<long, List<ShipCostEntity>> costsOfSource = sourceIds.Length == 0
            ? []
            : (await _dbContext.ShipCosts.AsNoTracking()
                .Where(cost => sourceIds.Contains(cost.ShipId) && cost.Amount > 0)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false))
                .GroupBy(cost => cost.ShipId)
                .ToDictionary(group => group.Key, group => group.ToList());

        long[] designIds = [.. ships.Select(ship => ship.ShipDesignId).Distinct()];
        Dictionary<long, (string Name, int HullPartTypeId)> designs = (await _dbContext.ShipDesigns.AsNoTracking()
            .Where(design => designIds.Contains(design.Id))
            .Select(design => new { design.Id, design.Name, design.HullPartTypeId })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false))
            .ToDictionary(design => design.Id, design => (design.Name, design.HullPartTypeId));
        Dictionary<string, PlayerLedger> ledgers = players.ToDictionary(playerId => playerId, _ => new PlayerLedger(designs), StringComparer.Ordinal);
        HashSet<long> destroyed = [];

        foreach (BattleShipResult shipResult in result.Ships)
        {
            if (!shipById.TryGetValue(shipResult.ShipId, out ShipEntity? ship))
            {
                continue;
            }

            PlayerLedger ledger = LedgerOf(ledgers, ship.PlayerId);

            if (shipResult.Destroyed)
            {
                destroyed.Add(ship.Id);
                ledger.Lose(ship.ShipDesignId, ship.Crew);

                continue;
            }

            Wound(ship, shipResult, ledger);
        }

        await ReplaceHoldsAsync(result, fleets, fleetOfShip, destroyed, now, cancellationToken).ConfigureAwait(false);

        List<long> lostFleetIds = [];

        foreach (FleetEntity fleet in fleets)
        {
            List<FleetShipEntity> gone = [.. fleet.ShipIds.Where(entry => destroyed.Contains(entry.ShipId))];

            _dbContext.FleetShips.RemoveRange(gone);

            if (gone.Count == fleet.ShipIds.Count)
            {
                _dbContext.Fleets.Remove(fleet);
                lostFleetIds.Add(fleet.Id);
                LedgerOf(ledgers, fleet.PlayerId).FleetsLost.Add(fleet.Id);
            }
        }

        _dbContext.Ships.RemoveRange(ships.Where(ship => destroyed.Contains(ship.Id)));
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await StoreSalvageAsync(result, shipById, fleetOfShip, destroyed, costsOfSource, ledgers, now, cancellationToken).ConfigureAwait(false);

        foreach (FleetEntity fleet in fleets.Where(fleet => !lostFleetIds.Contains(fleet.Id)))
        {
            await _cargo.RecountFleetAsync(fleet.Id, now, cancellationToken).ConfigureAwait(false);
        }

        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        // A destroyed ship leaves every formation of its fleet, and a squadron it empties is deleted.
        foreach (FleetEntity fleet in fleets.Where(fleet => !lostFleetIds.Contains(fleet.Id) && fleet.ShipIds.Any(entry => destroyed.Contains(entry.ShipId))))
        {
            await _formations.SyncAsync(fleet.Id, cancellationToken).ConfigureAwait(false);
        }

        foreach (string playerId in players)
        {
            decimal perHour = await _dbContext.Ships.AsNoTracking()
                .Where(ship => ship.PlayerId == playerId)
                .SumAsync(ship => (decimal?)ship.UpkeepPerHour, cancellationToken)
                .ConfigureAwait(false) ?? 0m;

            await _economy.SetShipUpkeepPerHourAsync(playerId, perHour, cancellationToken).ConfigureAwait(false);
        }

        return new BattleConsequences([.. players.Select(playerId => ledgers[playerId].ToConsequences(playerId))]);
    }

    /// <summary>
    /// Writes what is left of a surviving ship: the hull, the armor and the condition of every copy of every stack.
    /// </summary>
    private static void Wound(ShipEntity ship, BattleShipResult result, PlayerLedger ledger)
    {
        ship.HullPoints = result.HullMax > 0 && result.Hull < result.HullMax - Epsilon ? Math.Max(0, result.Hull) : null;
        ship.ArmorPoints = result.ArmorMax > 0 && result.Armor < result.ArmorMax - Epsilon ? Math.Max(0, result.Armor) : null;

        Dictionary<long, ShipModuleEntity> stackById = ship.ModuleIds.Where(row => !row.IsHull).ToDictionary(row => row.Id);
        List<ShipModuleEntity> added = [];

        foreach (BattleStackResult stack in result.Stacks)
        {
            if (!stackById.TryGetValue(stack.StackId, out ShipModuleEntity? row) || stack.CopyPercents.Count == 0)
            {
                continue;
            }

            List<IGrouping<int, int>> groups =
            [
                .. stack.CopyPercents
                    .Select((percent, index) => (Percent: Math.Clamp(percent, 0, FullCondition), Index: index))
                    .GroupBy(copy => copy.Percent, copy => copy.Index)
                    .OrderBy(group => group.Min()),
            ];
            IGrouping<int, int> first = groups[0];

            row.ConditionPercent = first.Key;
            row.ConditionCode = ConditionOf(first.Key);
            row.Quantity = first.Count();

            foreach (IGrouping<int, int> other in groups.Skip(1))
            {
                added.Add(new ShipModuleEntity
                {
                    PartTypeId = row.PartTypeId,
                    MarkLevel = row.MarkLevel,
                    HasRaceBonus = row.HasRaceBonus,
                    ConditionPercent = other.Key,
                    ConditionCode = ConditionOf(other.Key),
                    Quantity = other.Count(),
                    IsHull = false,
                });
            }
        }

        foreach (ShipModuleEntity row in added)
        {
            ship.ModuleIds.Add(row);
        }

        int destroyedParts = (int)ship.ModuleIds.Where(row => !row.IsHull && row.ConditionCode == ShipModuleConditions.Destroyed).Sum(row => row.Quantity);
        bool damaged = ship.HullPoints is not null
            || ship.ArmorPoints is not null
            || ship.ModuleIds.Any(row => !row.IsHull && row.ConditionPercent < FullCondition);

        if (damaged)
        {
            int hullPercent = result.HullMax > 0 ? (int)Math.Round(result.Hull / result.HullMax * FullCondition) : 0;

            (string designName, int hullPartTypeId) = ledger.DesignOf(ship.ShipDesignId);

            ledger.Damaged.Add(new BattleDamagedShip(ship.Id, ship.ShipDesignId, designName, hullPartTypeId, Math.Clamp(hullPercent, 0, FullCondition), destroyedParts));
        }
    }

    private static string ConditionOf(int percent) =>
        percent <= 0
            ? ShipModuleConditions.Destroyed
            : percent < FullCondition
                ? ShipModuleConditions.Damaged
                : ShipModuleConditions.Intact;

    /// <summary>
    /// Writes the rounds and the drones the ships carry after the battle. The rows of those parts in the holds of a
    /// fleet are taken apart and written again for the surviving ships; the marks of the parts that are left are
    /// taken from the rows that were there, so the stock never changes its mark.
    /// </summary>
    private async Task ReplaceHoldsAsync(
        BattleResult result,
        IReadOnlyList<FleetEntity> fleets,
        IReadOnlyDictionary<long, FleetEntity> fleetOfShip,
        IReadOnlySet<long> destroyed,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (result.HoldPartTypeIds.Count == 0 || fleetOfShip.Count == 0)
        {
            return;
        }

        int[] partTypeIds = [.. result.HoldPartTypeIds];
        long[] shipIds = [.. fleetOfShip.Keys];
        List<ShipPartCargoEntity> rows = await _dbContext.ShipPartCargos
            .Where(row => shipIds.Contains(row.ShipId) && partTypeIds.Contains(row.PartTypeId))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (FleetEntity fleet in fleets)
        {
            Dictionary<long, int> positionOf = fleet.ShipIds.ToDictionary(entry => entry.ShipId, entry => entry.Position);

            foreach (int partTypeId in partTypeIds)
            {
                List<ShipPartCargoEntity> old = [.. rows
                    .Where(row => row.PartTypeId == partTypeId && positionOf.ContainsKey(row.ShipId))
                    .OrderBy(row => positionOf[row.ShipId])
                    .ThenBy(row => row.Id)];

                if (old.Count == 0)
                {
                    continue;
                }

                // The marks that are in the fleet, in the order of the rows, are handed out to the surviving ships.
                List<(int MarkLevel, bool HasRaceBonus, long Left)> marks = [.. old.Select(row => (row.MarkLevel, row.HasRaceBonus, row.Quantity))];

                _dbContext.ShipPartCargos.RemoveRange(old);

                foreach (BattleHoldResult hold in result.Holds
                    .Where(entry => entry.PartTypeId == partTypeId && positionOf.ContainsKey(entry.ShipId) && !destroyed.Contains(entry.ShipId))
                    .OrderBy(entry => entry.ShipId))
                {
                    long wanted = hold.Quantity;

                    for (int i = 0; i < marks.Count && wanted > 0; i++)
                    {
                        long taken = Math.Min(wanted, marks[i].Left);

                        if (taken <= 0)
                        {
                            continue;
                        }

                        marks[i] = (marks[i].MarkLevel, marks[i].HasRaceBonus, marks[i].Left - taken);
                        wanted -= taken;
                        _dbContext.ShipPartCargos.Add(new ShipPartCargoEntity
                        {
                            ShipId = hold.ShipId,
                            PartTypeId = partTypeId,
                            MarkLevel = marks[i].MarkLevel,
                            HasRaceBonus = marks[i].HasRaceBonus,
                            Quantity = taken,
                            UpdatedAt = now,
                        });
                    }
                }
            }
        }
    }

    /// <summary>
    /// Puts the debris the collectors picked up into their holds: each pick-up is made of the resources the assembly of
    /// the destroyed ship paid, in the shares of that payment, and only as much as the free room of the hold takes.
    /// </summary>
    private async Task StoreSalvageAsync(
        BattleResult result,
        IReadOnlyDictionary<long, ShipEntity> shipById,
        IReadOnlyDictionary<long, FleetEntity> fleetOfShip,
        IReadOnlySet<long> destroyed,
        IReadOnlyDictionary<long, List<ShipCostEntity>> costsOfSource,
        IReadOnlyDictionary<string, PlayerLedger> ledgers,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        SortedDictionary<long, SortedDictionary<int, long>> byCollector = [];

        foreach (BattleSalvageResult salvage in result.Salvage)
        {
            if (!shipById.ContainsKey(salvage.CollectorShipId)
                || destroyed.Contains(salvage.CollectorShipId)
                || !fleetOfShip.ContainsKey(salvage.CollectorShipId)
                || !costsOfSource.TryGetValue(salvage.SourceShipId, out List<ShipCostEntity>? costs))
            {
                continue;
            }

            double total = costs.Sum(cost => (double)cost.Amount);

            if (total <= 0 || !(salvage.Quantity > 0))
            {
                continue;
            }

            if (!byCollector.TryGetValue(salvage.CollectorShipId, out SortedDictionary<int, long>? amounts))
            {
                amounts = [];
                byCollector[salvage.CollectorShipId] = amounts;
            }

            foreach (ShipCostEntity cost in costs)
            {
                long amount = (long)Math.Floor(salvage.Quantity * cost.Amount / total);

                if (amount > 0)
                {
                    amounts[cost.ResourceTypeId] = amounts.GetValueOrDefault(cost.ResourceTypeId) + amount;
                }
            }
        }

        if (byCollector.Count == 0)
        {
            return;
        }

        IReadOnlyDictionary<int, decimal> weights = await _holds.ReadResourceWeightsAsync(cancellationToken).ConfigureAwait(false);
        long[] collectorIds = [.. byCollector.Keys];
        List<ShipCargoEntity> cargoRows = await _dbContext.ShipCargos
            .Where(row => collectorIds.Contains(row.ShipId))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        Dictionary<long, Dictionary<long, ShipHold>> holdsOfFleet = [];

        foreach (long fleetId in collectorIds.Select(id => fleetOfShip[id].Id).Distinct())
        {
            holdsOfFleet[fleetId] = (await _holds.ReadAsync(fleetId, cancellationToken).ConfigureAwait(false)).ToDictionary(hold => hold.ShipId);
        }

        foreach ((long collectorId, SortedDictionary<int, long> amounts) in byCollector)
        {
            FleetEntity fleet = fleetOfShip[collectorId];
            ShipEntity collector = shipById[collectorId];

            if (!holdsOfFleet[fleet.Id].TryGetValue(collectorId, out ShipHold? hold))
            {
                continue;
            }

            foreach ((int resourceId, long amount) in amounts)
            {
                decimal weight = weights.GetValueOrDefault(resourceId);
                long taken = weight > 0m ? hold.Take(amount, weight) : amount;

                if (taken <= 0)
                {
                    continue;
                }

                ShipCargoEntity? row = cargoRows.FirstOrDefault(entry => entry.ShipId == collectorId && entry.ResourceId == resourceId);

                if (row is null)
                {
                    row = new ShipCargoEntity { ShipId = collectorId, ResourceId = resourceId };
                    cargoRows.Add(row);
                    _dbContext.ShipCargos.Add(row);
                }

                row.Amount += taken;
                row.UpdatedAt = now;
                LedgerOf(ledgers, collector.PlayerId).AddDebris(resourceId, taken);
            }
        }

        // The recount of the cargo of a fleet reads the holds from the database, so the rows are saved first.
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static PlayerLedger LedgerOf(IReadOnlyDictionary<string, PlayerLedger> ledgers, string playerId) =>
        ledgers.TryGetValue(playerId, out PlayerLedger? ledger)
            ? ledger
            : throw new InvalidOperationException("A ship of the battle belongs to a player that has no fleet in it.");

    private sealed class PlayerLedger
    {
        private readonly SortedDictionary<long, (int Count, long Crew)> _losses = [];
        private readonly SortedDictionary<int, long> _debris = [];
        private readonly IReadOnlyDictionary<long, (string Name, int HullPartTypeId)> _designs;

        public PlayerLedger(IReadOnlyDictionary<long, (string Name, int HullPartTypeId)> designs)
        {
            _designs = designs;
        }

        public (string Name, int HullPartTypeId) DesignOf(long designId) => _designs.GetValueOrDefault(designId);

        public List<BattleDamagedShip> Damaged { get; } = [];

        public List<long> FleetsLost { get; } = [];

        public void Lose(long designId, long crew)
        {
            (int count, long crewLost) = _losses.GetValueOrDefault(designId);
            _losses[designId] = (count + 1, crewLost + crew);
        }

        public void AddDebris(int resourceId, long amount) =>
            _debris[resourceId] = _debris.GetValueOrDefault(resourceId) + amount;

        public BattlePlayerConsequences ToConsequences(string playerId) =>
            new(
                playerId,
                [.. _losses.Select(entry => new BattleLossLine(entry.Key, DesignOf(entry.Key).Name ?? string.Empty, DesignOf(entry.Key).HullPartTypeId, entry.Value.Count, entry.Value.Crew))],
                [.. Damaged.OrderBy(ship => ship.ShipId)],
                [.. _debris.Select(entry => new BattleDebrisLine(entry.Key, entry.Value))],
                [.. FleetsLost.Order()]);
    }
}
