using Aetheris.Core.Errors;
using Aetheris.Fleet.Api;
using Aetheris.Fleet.Configuration;
using Aetheris.Fleet.Data.Entities;
using Aetheris.Planets;
using Aetheris.Planets.Api;
using Aetheris.Production;
using Aetheris.Production.Api;
using Aetheris.World.Api;
using Microsoft.EntityFrameworkCore;

namespace Aetheris.Fleet.Services;

/// <summary>
/// The repair of a ship that a battle damaged (task 00066).
/// </summary>
/// <remarks>
/// <para>
/// A repair is a record of the same shipyard queue as an assembly, so it takes a place, waits its turn and ends by the
/// same event of the scheduler. It is paid when it enters: the credits and the materials are a share of what the
/// assembly of the ship cost, the whole parts that replace the damaged ones come from the storage of the parts of the
/// body, and a cancellation returns all of it. When the repair ends the hull and the armor are whole, every damaged or
/// destroyed part is a whole one, and the damaged parts that were taken off go to the storage as stacks of their own
/// condition. A destroyed part is scrap: a stack of the storage holds a part that works.
/// </para>
/// <para>
/// A ship that is in a fleet is not repaired, as it is not taken apart: it leaves the fleet first. A ship under repair
/// neither joins a fleet nor is taken apart.
/// </para>
/// </remarks>
public sealed partial class ShipyardQueueService
{
    private const int WholeCondition = 100;

    /// <summary>
    /// Puts the repair of a ship into the shipyard queue of the body it stands on and pays for it.
    /// </summary>
    /// <param name="playerId">The player.</param>
    /// <param name="shipId">The ship.</param>
    /// <param name="planetBuildingId">The shipyard, or <see langword="null"/> to take the shipyard of the body.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The shipyard after the change.</returns>
    public Task<ShipyardViewDto> RepairAsync(
        string playerId,
        long shipId,
        long? planetBuildingId,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(playerId);

        return _unitOfWork.RunAsync(
            async () =>
            {
                ShipEntity ship = await _dbContext.Ships
                    .Include(entry => entry.ModuleIds)
                    .SingleOrDefaultAsync(entry => entry.Id == shipId && entry.PlayerId == playerId, cancellationToken)
                    .ConfigureAwait(false)
                    ?? throw new GameException(FleetErrorCodes.ShipUnknown, "The ship does not exist.");

                PlanetFacts facts = await OwnedPlanetAsync(playerId, ship.PlanetId, cancellationToken).ConfigureAwait(false);
                await LockStateAsync(ship.PlanetId, cancellationToken).ConfigureAwait(false);

                // The lock of the fleets of the player is the one a fleet command takes: the ship does not join a fleet while it is queued.
                await FleetLocks.LockPlayerAsync(_dbContext, playerId, cancellationToken).ConfigureAwait(false);

                if (await _dbContext.FleetShips.AsNoTracking().AnyAsync(entry => entry.ShipId == shipId, cancellationToken).ConfigureAwait(false))
                {
                    throw new GameException(FleetErrorCodes.ShipInFleet, "The ship is in a fleet.");
                }

                List<ShipyardOrderEntity> queue = await LoadQueueAsync(ship.PlanetId, cancellationToken).ConfigureAwait(false);
                await CompleteDueAsync(playerId, facts, queue, _clock.GameNow, cancellationToken).ConfigureAwait(false);

                if (queue.Any(order => order.RepairShipId == shipId))
                {
                    throw new GameException(FleetErrorCodes.ShipUnderRepair, "The ship is being repaired.");
                }

                Yard yard = await YardAsync(playerId, ship.PlanetId, planetBuildingId, required: true, cancellationToken).ConfigureAwait(false);
                FleetSettings settings = FleetSettings.From(_config);

                if (queue.Count >= Places(settings, yard.Effects))
                {
                    throw new GameException(FleetErrorCodes.ShipyardQueueFull, "The queue of the shipyard has no free place.");
                }

                ShipCatalogDto catalog = await _production.GetShipCatalogAsync(cancellationToken).ConfigureAwait(false);
                ResourceKinds kinds = await KindsAsync(cancellationToken).ConfigureAwait(false);
                List<ShipCostEntity> costs = await _dbContext.ShipCosts.AsNoTracking()
                    .Where(cost => cost.ShipId == shipId)
                    .ToListAsync(cancellationToken)
                    .ConfigureAwait(false);
                RepairPlan plan = PlanRepair(ship, catalog, kinds, settings, costs)
                    ?? throw new GameException(FleetErrorCodes.ShipNotDamaged, "The ship is not damaged.");

                await _parts.LockAsync(ship.PlanetId, facts.SectorId, cancellationToken).ConfigureAwait(false);

                IReadOnlyList<ShipPartStack> stock = await _parts.ReadAsync(
                    ship.PlanetId,
                    [.. plan.Parts.Select(line => line.PartTypeId)],
                    cancellationToken).ConfigureAwait(false);

                if (plan.Parts.Any(line => Available(stock, line) < line.Quantity))
                {
                    throw new GameException(FleetErrorCodes.RepairPartMissing, "The body lacks the whole parts that replace the damaged ones.");
                }

                IReadOnlyDictionary<int, long> planetBalance = plan.Materials.Count > 0
                    ? await _resources.GetBalanceAsync(ship.PlanetId, playerId, cancellationToken).ConfigureAwait(false)
                    : new Dictionary<int, long>();
                IReadOnlyDictionary<int, long> currencyBalance = plan.Currencies.Count > 0
                    ? await _economy.GetBalancesAsync(playerId, cancellationToken).ConfigureAwait(false)
                    : new Dictionary<int, long>();
                string? reason = RepairShortReason(plan, planetBalance, currencyBalance);

                if (reason is not null)
                {
                    throw new GameException(reason, "The repair cannot be paid.");
                }

                try
                {
                    await _parts.TakeMarkedAsync(
                        ship.PlanetId,
                        [.. plan.Parts.Select(line => new ShipPartRequest(line.PartTypeId, line.MarkLevel, line.HasRaceBonus, line.Quantity))],
                        cancellationToken).ConfigureAwait(false);
                }
                catch (GameException exception) when (exception.Code == ForeignPartMissing)
                {
                    throw new GameException(FleetErrorCodes.RepairPartMissing, "The body lacks the whole parts that replace the damaged ones.");
                }

                if (plan.Materials.Count > 0)
                {
                    await _resources.TakeAsync(ship.PlanetId, playerId, plan.Materials, cancellationToken).ConfigureAwait(false);
                }

                if (plan.Currencies.Count > 0)
                {
                    await _economy.TakeAsync(playerId, plan.Currencies, cancellationToken).ConfigureAwait(false);
                }

                DateTimeOffset now = _clock.GameNow;
                PlanetBuildingLevelById building = yard.Building
                    ?? throw new GameException(FleetErrorCodes.ShipyardMissing, "The body has no shipyard.");
                ShipyardOrderEntity order = new()
                {
                    PlayerId = playerId,
                    PlanetId = ship.PlanetId,
                    PlanetBuildingId = building.PlanetBuildingId,
                    ShipDesignId = ship.ShipDesignId,
                    Position = queue.Count + 1,
                    Quantity = 1,
                    ProducedQuantity = 0,
                    BaseDurationSeconds = plan.Seconds,
                    Crew = 0,
                    UpkeepPerHour = 0m,
                    CreatedAt = now,
                    Kind = ShipyardOrderKinds.Repair,
                    RepairShipId = shipId,
                    CostIds =
                    [
                        .. plan.Currencies.Concat(plan.Materials)
                            .OrderBy(cost => cost.Key)
                            .Select(cost => new ShipyardOrderCostEntity { ResourceTypeId = cost.Key, Amount = cost.Value }),
                    ],
                    PartIds =
                    [
                        .. plan.Parts.Select(line => new ShipyardOrderPartEntity
                        {
                            PartTypeId = line.PartTypeId,
                            MarkLevel = line.MarkLevel,
                            HasRaceBonus = line.HasRaceBonus,
                            ConditionPercent = PartConditions.Full,
                            Quantity = line.Quantity,
                            IsHull = false,
                        }),
                    ],
                };

                _dbContext.ShipyardOrders.Add(order);
                queue.Add(order);
                await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                await StartNextAsync(queue, now, cancellationToken).ConfigureAwait(false);

                return await ViewAsync(playerId, ship.PlanetId, yard, queue, settings, cancellationToken).ConfigureAwait(false);
            },
            cancellationToken);
    }

    /// <summary>
    /// Ends a repair record: the ship is whole again, and the damaged parts it gave up go to the storage.
    /// </summary>
    private async Task FinishRepairAsync(ShipyardOrderEntity order, CancellationToken cancellationToken)
    {
        ShipEntity? ship = await _dbContext.Ships
            .Include(entry => entry.ModuleIds)
            .SingleOrDefaultAsync(entry => entry.Id == order.RepairShipId, cancellationToken)
            .ConfigureAwait(false);

        if (ship is null)
        {
            return;
        }

        List<ShipModuleEntity> damaged = [.. ship.ModuleIds.Where(row => !row.IsHull && row.ConditionPercent < WholeCondition)];
        List<ShipPartStack> scrapped =
        [
            .. damaged
                .Where(row => row.ConditionPercent >= 1 && row.Quantity > 0)
                .Select(row => new ShipPartStack(row.PartTypeId, row.MarkLevel, row.HasRaceBonus, row.ConditionPercent, row.Quantity)),
        ];

        if (scrapped.Count > 0)
        {
            await _parts.AddAsync(order.PlanetId, scrapped, cancellationToken).ConfigureAwait(false);
        }

        foreach (ShipModuleEntity row in damaged)
        {
            row.ConditionPercent = WholeCondition;
            row.ConditionCode = ShipModuleConditions.Intact;
        }

        // The rows that are whole and alike are one stack again.
        foreach (IGrouping<(int PartTypeId, int MarkLevel, bool HasRaceBonus), ShipModuleEntity> group in ship.ModuleIds
            .Where(row => !row.IsHull)
            .GroupBy(row => (row.PartTypeId, row.MarkLevel, row.HasRaceBonus)))
        {
            List<ShipModuleEntity> rows = [.. group.OrderBy(row => row.Id)];

            if (rows.Count <= 1)
            {
                continue;
            }

            rows[0].Quantity = rows.Sum(row => row.Quantity);

            foreach (ShipModuleEntity extra in rows.Skip(1))
            {
                ship.ModuleIds.Remove(extra);
                _dbContext.ShipModules.Remove(extra);
            }
        }

        ship.HullPoints = null;
        ship.ArmorPoints = null;
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Counts what the repair of a ship takes, or <see langword="null"/> when the ship is not damaged.
    /// </summary>
    private static RepairPlan? PlanRepair(
        ShipEntity ship,
        ShipCatalogDto catalog,
        ResourceKinds kinds,
        FleetSettings settings,
        IReadOnlyCollection<ShipCostEntity> shipCosts)
    {
        Dictionary<int, ShipHullDto> hulls = catalog.Hulls.ToDictionary(hull => hull.Id);
        Dictionary<int, ShipModuleDto> modules = catalog.Modules.ToDictionary(module => module.Id);
        List<ShipModuleEntity> damagedRows = [.. ship.ModuleIds.Where(row => !row.IsHull && row.ConditionPercent < WholeCondition && row.Quantity > 0)];

        if (ship.HullPoints is null && ship.ArmorPoints is null && damagedRows.Count == 0)
        {
            return null;
        }

        double hullMax = 0;
        long assemblySeconds = 0;

        foreach (ShipModuleEntity row in ship.ModuleIds.Where(row => row.IsHull))
        {
            if (hulls.TryGetValue(row.PartTypeId, out ShipHullDto? hull))
            {
                hullMax += (double)hull.Integrity * Math.Max(1, row.Quantity);
                assemblySeconds = Math.Max(assemblySeconds, hull.AssemblySeconds);
            }
        }

        double armorWhole = 0;
        double armorWorking = 0;
        decimal totalMass = 0m;
        decimal replacedMass = 0m;

        foreach (ShipModuleEntity row in ship.ModuleIds.Where(row => !row.IsHull))
        {
            if (!modules.TryGetValue(row.PartTypeId, out ShipModuleDto? part))
            {
                continue;
            }

            decimal mass = part.Weight * row.Quantity;
            totalMass += mass;

            if (row.ConditionPercent < WholeCondition)
            {
                replacedMass += mass;
            }

            if (ShipModuleClassification.IsArmorPlate(part))
            {
                armorWhole += (double)part.Integrity * row.Quantity;
                armorWorking += (double)part.Integrity * row.Quantity * row.ConditionPercent / WholeCondition;
            }
        }

        double hullNow = ship.HullPoints ?? hullMax;
        double armorNow = Math.Min(ship.ArmorPoints ?? armorWorking, armorWorking);
        decimal lostDefense = RepairCostCalculator.LostDefenseShare(hullNow, hullMax, armorNow, armorWhole);
        decimal lostModules = RepairCostCalculator.LostModuleShare(replacedMass, totalMass);
        decimal factor = RepairCostCalculator.CostFactor(settings, lostDefense, lostModules);
        Dictionary<int, long> materials = [];
        Dictionary<int, long> currencies = [];

        foreach (ShipCostEntity cost in shipCosts.OrderBy(entry => entry.ResourceTypeId))
        {
            if (kinds.PopulationId == cost.ResourceTypeId)
            {
                continue;
            }

            long amount = ShipyardAssembly.Share(cost.Amount, factor);

            if (amount <= 0)
            {
                continue;
            }

            if (kinds.CurrencyIds.Contains(cost.ResourceTypeId) || kinds.CreditId == cost.ResourceTypeId)
            {
                currencies[cost.ResourceTypeId] = amount;
            }
            else
            {
                materials[cost.ResourceTypeId] = amount;
            }
        }

        List<QuotedPart> parts =
        [
            .. damagedRows
                .GroupBy(row => (row.PartTypeId, row.MarkLevel, row.HasRaceBonus))
                .OrderBy(group => group.Key.PartTypeId)
                .ThenBy(group => group.Key.MarkLevel)
                .ThenBy(group => group.Key.HasRaceBonus)
                .Select(group => new QuotedPart(group.Key.PartTypeId, group.Key.MarkLevel, group.Key.HasRaceBonus, group.Sum(row => row.Quantity), false)),
        ];
        long hullSeconds = assemblySeconds < 1 ? settings.AssemblyMinSeconds : assemblySeconds;
        long seconds = RepairCostCalculator.Seconds(settings, hullSeconds, RepairCostCalculator.LostShare(lostDefense, lostModules));

        return new RepairPlan(parts, materials, currencies, seconds);
    }

    private static string? RepairShortReason(
        RepairPlan plan,
        IReadOnlyDictionary<int, long> planetBalance,
        IReadOnlyDictionary<int, long> currencyBalance)
    {
        if (plan.Materials.Any(cost => planetBalance.GetValueOrDefault(cost.Key) < cost.Value)
            || plan.Currencies.Any(cost => currencyBalance.GetValueOrDefault(cost.Key) < cost.Value))
        {
            return FleetErrorCodes.ResourcesShort;
        }

        return null;
    }

    private static bool IsDamaged(ShipEntity ship) =>
        ship.HullPoints is not null
        || ship.ArmorPoints is not null
        || ship.ModuleIds.Any(row => !row.IsHull && row.ConditionPercent < WholeCondition);

    /// <summary>
    /// Counts what the repair of every damaged ship of a player takes, in a fixed number of queries per body: the costs
    /// of the ships, the stock of the parts, the balances and the multiplier of the time.
    /// </summary>
    private async Task<Dictionary<long, ShipRepairEstimateDto>> RepairEstimatesAsync(
        string playerId,
        IReadOnlyList<ShipEntity> ships,
        ShipCatalogDto catalog,
        ResourceKinds kinds,
        IReadOnlySet<long> underRepair,
        CancellationToken cancellationToken)
    {
        List<ShipEntity> damaged = [.. ships.Where(ship => IsDamaged(ship) && !underRepair.Contains(ship.Id))];

        if (damaged.Count == 0)
        {
            return [];
        }

        FleetSettings settings = FleetSettings.From(_config);
        long[] ids = [.. damaged.Select(ship => ship.Id)];
        ILookup<long, ShipCostEntity> costsOfShip = (await _dbContext.ShipCosts.AsNoTracking()
                .Where(cost => ids.Contains(cost.ShipId))
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false))
            .ToLookup(cost => cost.ShipId);
        IReadOnlyDictionary<int, PartRecipeFacts> facts = await _parts.GetPartFactsAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<int, long> currencyBalance = await _economy.GetBalancesAsync(playerId, cancellationToken).ConfigureAwait(false);
        Dictionary<long, ShipRepairEstimateDto> estimates = [];

        foreach (IGrouping<long, ShipEntity> body in damaged.GroupBy(ship => ship.PlanetId))
        {
            Dictionary<long, RepairPlan> plans = [];

            foreach (ShipEntity ship in body)
            {
                RepairPlan? plan = PlanRepair(ship, catalog, kinds, settings, [.. costsOfShip[ship.Id]]);

                if (plan is not null)
                {
                    plans[ship.Id] = plan;
                }
            }

            if (plans.Count == 0)
            {
                continue;
            }

            int[] partTypeIds = [.. plans.Values.SelectMany(plan => plan.Parts).Select(line => line.PartTypeId).Distinct()];
            IReadOnlyList<ShipPartStack> stock = partTypeIds.Length == 0
                ? []
                : await _parts.ReadAsync(body.Key, partTypeIds, cancellationToken).ConfigureAwait(false);
            IReadOnlyDictionary<int, long> planetBalance = await _resources.GetBalanceAsync(body.Key, playerId, cancellationToken).ConfigureAwait(false);
            decimal multiplier = await _research.ShipyardTimeMultiplierAsync(playerId, body.Key, cancellationToken).ConfigureAwait(false);

            foreach ((long shipId, RepairPlan plan) in plans)
            {
                bool partsShort = plan.Parts.Any(line => Available(stock, line) < line.Quantity);
                string? reason = partsShort ? FleetErrorCodes.RepairPartMissing : RepairShortReason(plan, planetBalance, currencyBalance);
                estimates[shipId] = new ShipRepairEstimateDto(
                    [
                        .. plan.Currencies
                            .Select(cost => new ShipyardCostDto(cost.Key, cost.Value, kinds.NameKeys.GetValueOrDefault(cost.Key), currencyBalance.GetValueOrDefault(cost.Key)))
                            .Concat(plan.Materials.Select(cost => new ShipyardCostDto(cost.Key, cost.Value, kinds.NameKeys.GetValueOrDefault(cost.Key), planetBalance.GetValueOrDefault(cost.Key))))
                            .OrderBy(cost => cost.ResourceTypeId),
                    ],
                    [
                        .. plan.Parts.Select(line => new ShipyardPartDto(
                            line.PartTypeId,
                            facts.TryGetValue(line.PartTypeId, out PartRecipeFacts? known) ? known.NameKey : string.Empty,
                            line.MarkLevel,
                            line.HasRaceBonus,
                            line.Quantity,
                            Available(stock, line),
                            false)),
                    ],
                    ShipyardAssembly.Scale(plan.Seconds, multiplier),
                    reason is null,
                    reason);
            }
        }

        return estimates;
    }

    /// <summary>What a repair takes: the whole parts, the materials of the body, the currencies and the time without the technology.</summary>
    private sealed record RepairPlan(
        IReadOnlyList<QuotedPart> Parts,
        Dictionary<int, long> Materials,
        Dictionary<int, long> Currencies,
        long Seconds);
}
