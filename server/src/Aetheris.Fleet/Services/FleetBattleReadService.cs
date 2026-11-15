using Aetheris.Fleet.Api;
using Aetheris.Fleet.Data;
using Microsoft.EntityFrameworkCore;

namespace Aetheris.Fleet.Services;

/// <summary>
/// Reads fleets and ships for the battles (task 00064). It only reads, in a fixed number of queries.
/// </summary>
public sealed class FleetBattleReadService
{
    private readonly FleetDbContext _dbContext;
    private readonly FleetHoldService _holds;

    /// <summary>
    /// Initializes a new instance of the <see cref="FleetBattleReadService"/> class.
    /// </summary>
    /// <param name="dbContext">The fleet context.</param>
    /// <param name="holds">The holds of the ships.</param>
    public FleetBattleReadService(FleetDbContext dbContext, FleetHoldService holds)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(holds);

        _dbContext = dbContext;
        _holds = holds;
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
                [.. costsOfShip[ship.Id]])),
        ];
    }
}
