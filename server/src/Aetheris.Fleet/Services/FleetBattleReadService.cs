using Aetheris.Fleet.Api;
using Aetheris.Fleet.Data;
using Aetheris.Fleet.Data.Entities;
using Aetheris.Production;
using Aetheris.Production.Api;
using Microsoft.EntityFrameworkCore;

namespace Aetheris.Fleet.Services;

/// <summary>
/// Reads fleets and ships for the battles (task 00064). It only reads, in a fixed number of queries.
/// </summary>
public sealed class FleetBattleReadService
{
    private const int WholeCondition = 100;

    private readonly FleetDbContext _dbContext;
    private readonly FleetHoldService _holds;
    private readonly IProductionModule _production;
    private readonly IPartStock _parts;

    /// <summary>
    /// Initializes a new instance of the <see cref="FleetBattleReadService"/> class.
    /// </summary>
    /// <param name="dbContext">The fleet context.</param>
    /// <param name="holds">The holds of the ships.</param>
    /// <param name="production">The catalog of the ships.</param>
    /// <param name="parts">The facts of the parts.</param>
    public FleetBattleReadService(FleetDbContext dbContext, FleetHoldService holds, IProductionModule production, IPartStock parts)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(holds);
        ArgumentNullException.ThrowIfNull(production);
        ArgumentNullException.ThrowIfNull(parts);

        _dbContext = dbContext;
        _holds = holds;
        _production = production;
        _parts = parts;
    }

    /// <summary>
    /// Reads the projects of a player that a training battle can take (task 00074), in a fixed number of queries. A project whose hull or parts are
    /// gone from the catalog, whose hull is a drone or archived, is not offered: it could not be built either.
    /// </summary>
    /// <param name="playerId">The player.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The projects, in the order of their identifiers.</returns>
    public async Task<IReadOnlyList<TrainingDesignDto>> GetTrainingDesignsAsync(string playerId, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(playerId);

        List<ShipDesignEntity> designs = await _dbContext.ShipDesigns.AsNoTracking()
            .Where(design => design.OwnerPlayerId == playerId && !design.IsArchived)
            .OrderBy(design => design.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (designs.Count == 0)
        {
            return [];
        }

        long[] designIds = [.. designs.Select(design => design.Id)];
        ILookup<long, ShipDesignSlotEntity> slotsOfDesign = (await _dbContext.ShipDesignSlots.AsNoTracking()
            .Where(slot => designIds.Contains(slot.DesignId))
            .OrderBy(slot => slot.SlotIndex)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false))
            .ToLookup(slot => slot.DesignId);
        ShipCatalogDto catalog = await _production.GetShipCatalogAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<int, PartRecipeFacts> facts = await _parts.GetPartFactsAsync(cancellationToken).ConfigureAwait(false);
        Dictionary<int, ShipHullDto> hulls = catalog.Hulls.ToDictionary(hull => hull.Id);
        Dictionary<int, ShipModuleDto> modules = catalog.Modules.ToDictionary(module => module.Id);
        List<TrainingDesignDto> result = [];

        foreach (ShipDesignEntity design in designs)
        {
            if (!hulls.TryGetValue(design.HullPartTypeId, out ShipHullDto? hull)
                || hull.IsArchived
                || string.Equals(hull.Role, HullRoles.Drone, StringComparison.Ordinal)
                || !facts.TryGetValue(hull.Id, out PartRecipeFacts? hullFacts))
            {
                continue;
            }

            List<ShipDesignSlotEntity> slots = [.. slotsOfDesign[design.Id]];

            if (slots.Any(slot => !modules.ContainsKey(slot.PartTypeId)))
            {
                continue;
            }

            // The stacks are the ones a finished ship carries: the hull first, then the parts grouped the way the assembly groups them.
            List<BattleShipModuleDto> stacks =
            [
                new BattleShipModuleDto(1, hull.Id, hullFacts.MarkLevel, WholeCondition, ShipModuleConditions.Intact, 1, true, null),
            ];
            decimal capacity = hull.HoldCapacity;

            foreach (IGrouping<(int PartTypeId, int MarkLevel, bool HasRaceBonus), ShipDesignSlotEntity> group in slots
                .GroupBy(slot => (slot.PartTypeId, slot.MarkLevel, slot.HasRaceBonus))
                .OrderBy(group => group.Key.PartTypeId)
                .ThenBy(group => group.Key.MarkLevel)
                .ThenBy(group => group.Key.HasRaceBonus))
            {
                stacks.Add(new BattleShipModuleDto(
                    stacks.Count + 1,
                    group.Key.PartTypeId,
                    group.Key.MarkLevel,
                    WholeCondition,
                    ShipModuleConditions.Intact,
                    group.LongCount(),
                    false,
                    group.OrderBy(slot => slot.SlotIndex).Select(slot => (short?)slot.PowerPriority).First()));
                capacity += modules[group.Key.PartTypeId].CargoCapacity * group.Count();
            }

            result.Add(new TrainingDesignDto(design.Id, design.Name, hull.Id, hull.NameKey, hull.PartGroupNameKey, (long)Math.Floor(capacity), stacks));
        }

        return result;
    }

    /// <summary>
    /// Reads the holds of a fleet for a battle: the room of every ship and the parts of the fleet summed
    /// over its ships. The count of the queries does not depend on the number of the ships.
    /// </summary>
    /// <param name="fleetId">The fleet.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The holds.</returns>
    public async Task<BattleHoldDto> GetHoldAsync(long fleetId, CancellationToken cancellationToken)
    {
        IReadOnlyList<ShipHold> holds = await _holds.ReadAsync(fleetId, cancellationToken).ConfigureAwait(false);
        long[] shipIds = [.. holds.Select(hold => hold.ShipId)];
        var stacks = await _dbContext.ShipPartCargos.AsNoTracking()
            .Where(cargo => shipIds.Contains(cargo.ShipId) && cargo.Quantity > 0)
            .GroupBy(cargo => cargo.PartTypeId)
            .Select(group => new { PartTypeId = group.Key, Quantity = group.Sum(cargo => cargo.Quantity) })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        List<BattleHoldPartDto> parts = [.. stacks.OrderBy(stack => stack.PartTypeId).Select(stack => new BattleHoldPartDto(stack.PartTypeId, stack.Quantity))];

        return new BattleHoldDto(fleetId, [.. holds.Select(hold => new BattleHoldShipDto(hold.ShipId, hold.Capacity, hold.Free))], parts);
    }

    /// <summary>
    /// Reads fleets with their ships in two queries. A fleet that does not exist is skipped.
    /// </summary>
    /// <param name="fleetIds">The fleets.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The fleets, in the order of their identifiers.</returns>
    public async Task<IReadOnlyList<BattleFleetDto>> GetFleetsAsync(
        IReadOnlyCollection<long> fleetIds,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(fleetIds);

        long[] ids = [.. fleetIds.Distinct().Order()];

        if (ids.Length == 0)
        {
            return [];
        }

        var fleets = await _dbContext.Fleets.AsNoTracking()
            .Where(fleet => ids.Contains(fleet.Id))
            .OrderBy(fleet => fleet.Id)
            .Select(fleet => new { fleet.Id, fleet.PlayerId, fleet.Name })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var members = await _dbContext.FleetShips.AsNoTracking()
            .Where(entry => ids.Contains(entry.FleetId))
            .OrderBy(entry => entry.FleetId)
            .ThenBy(entry => entry.Position)
            .Select(entry => new { entry.FleetId, entry.ShipId })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        ILookup<long, long> shipsOfFleet = members.ToLookup(entry => entry.FleetId, entry => entry.ShipId);

        return [.. fleets.Select(fleet => new BattleFleetDto(fleet.Id, fleet.PlayerId, fleet.Name, [.. shipsOfFleet[fleet.Id]]))];
    }

    /// <summary>
    /// Reads ships with their stacks in two queries. A ship that does not exist is skipped.
    /// </summary>
    /// <param name="shipIds">The ships.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The ships, in the order of their identifiers.</returns>
    public async Task<IReadOnlyList<BattleShipDto>> GetShipsAsync(
        IReadOnlyCollection<long> shipIds,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(shipIds);

        long[] ids = [.. shipIds.Distinct().Order()];

        if (ids.Length == 0)
        {
            return [];
        }

        var ships = await _dbContext.Ships.AsNoTracking()
            .Where(ship => ids.Contains(ship.Id))
            .OrderBy(ship => ship.Id)
            .Select(ship => new
            {
                ship.Id,
                ship.ShipDesignId,
                ship.HullPoints,
                ship.ArmorPoints,
                Cost = _dbContext.ShipCosts.Where(cost => cost.ShipId == ship.Id).Sum(cost => (decimal)cost.Amount),
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        long[] designIds = [.. ships.Select(ship => ship.ShipDesignId).Distinct()];
        Dictionary<long, string> designNames = await _dbContext.ShipDesigns.AsNoTracking()
            .Where(design => designIds.Contains(design.Id))
            .ToDictionaryAsync(design => design.Id, design => design.Name, cancellationToken)
            .ConfigureAwait(false);
        var modules = await (
            from module in _dbContext.ShipModules.AsNoTracking()
            join ship in _dbContext.Ships.AsNoTracking() on module.ShipId equals ship.Id
            where ids.Contains(module.ShipId)
            orderby module.ShipId, module.Id
            select new
            {
                module.ShipId,
                Stack = new BattleShipModuleDto(
                    module.Id,
                    module.PartTypeId,
                    module.MarkLevel,
                    module.ConditionPercent,
                    module.ConditionCode,
                    module.Quantity,
                    module.IsHull,
                    _dbContext.ShipDesignSlots
                        .Where(slot => slot.DesignId == ship.ShipDesignId
                            && slot.PartTypeId == module.PartTypeId
                            && slot.MarkLevel == module.MarkLevel)
                        .OrderBy(slot => slot.SlotIndex)
                        .Select(slot => (short?)slot.PowerPriority)
                        .FirstOrDefault()),
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        ILookup<long, BattleShipModuleDto> stacksOfShip = modules.ToLookup(entry => entry.ShipId, entry => entry.Stack);
        var costs = await _dbContext.ShipCosts.AsNoTracking()
            .Where(cost => ids.Contains(cost.ShipId) && cost.Amount > 0)
            .OrderBy(cost => cost.ShipId)
            .ThenBy(cost => cost.ResourceTypeId)
            .Select(cost => new { cost.ShipId, Line = new BattleShipCostDto(cost.ResourceTypeId, cost.Amount) })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        ILookup<long, BattleShipCostDto> costsOfShip = costs.ToLookup(entry => entry.ShipId, entry => entry.Line);

        return
        [
            .. ships.Select(ship => new BattleShipDto(
                ship.Id,
                ship.ShipDesignId,
                ship.Cost,
                [.. stacksOfShip[ship.Id]],
                ship.HullPoints,
                ship.ArmorPoints,
                [.. costsOfShip[ship.Id]],
                designNames.GetValueOrDefault(ship.ShipDesignId, string.Empty))),
        ];
    }
}
