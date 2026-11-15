namespace Aetheris.Fleet.Api;

/// <summary>
/// A fleet as a battle needs to know it (task 00064): who owns it and which ships it holds.
/// </summary>
/// <param name="FleetId">The fleet.</param>
/// <param name="PlayerId">The owner.</param>
/// <param name="Name">The name of the fleet.</param>
/// <param name="ShipIds">The ships of the fleet, in the order of their places in it.</param>
public sealed record BattleFleetDto(long FleetId, string PlayerId, string Name, IReadOnlyList<long> ShipIds);

/// <summary>
/// One fitted stack of a ship as a battle reads it.
/// </summary>
/// <param name="ModuleId">The stack. The first copy keeps this identifier.</param>
/// <param name="PartTypeId">The part.</param>
/// <param name="MarkLevel">The mark.</param>
/// <param name="ConditionPercent">The condition in percent. One hundred is whole.</param>
/// <param name="ConditionCode">The condition of the stack, one of the codes of the ship modules.</param>
/// <param name="Quantity">How many copies the stack holds.</param>
/// <param name="IsHull">Whether the stack is the hull.</param>
/// <param name="SlotPriority">The shutdown order saved on the matching slot of the project, or none.</param>
public sealed record BattleShipModuleDto(
    long ModuleId,
    int PartTypeId,
    int MarkLevel,
    int ConditionPercent,
    string ConditionCode,
    long Quantity,
    bool IsHull,
    short? SlotPriority);

/// <summary>
/// A ship as a battle reads it.
/// </summary>
/// <param name="ShipId">The ship.</param>
/// <param name="DesignId">The project the ship was built from.</param>
/// <param name="Cost">The sum of the resources the assembly paid.</param>
/// <param name="Modules">The stacks, hull included.</param>
public sealed record BattleShipDto(
    long ShipId,
    long DesignId,
    decimal Cost,
    IReadOnlyList<BattleShipModuleDto> Modules);

/// <summary>
/// The room of the hold of one ship of a fleet as a battle splits the common stock (task 00065).
/// </summary>
/// <param name="ShipId">The ship.</param>
/// <param name="Capacity">How much the hold of the ship takes, in tonnes.</param>
public sealed record BattleHoldShipDto(long ShipId, long Capacity);

/// <summary>
/// One stack of parts in the holds of a fleet: the drones and the rounds a battle splits (task 00065).
/// </summary>
/// <param name="PartTypeId">The part.</param>
/// <param name="Quantity">How many the whole fleet carries.</param>
public sealed record BattleHoldPartDto(int PartTypeId, long Quantity);

/// <summary>
/// The holds of a fleet as a battle needs them: the room of each ship and the parts the fleet carries in all of them (task 00065).
/// </summary>
/// <param name="FleetId">The fleet.</param>
/// <param name="Ships">The room of the hold of every ship.</param>
/// <param name="Parts">The stacks of parts the fleet carries, summed over its ships.</param>
public sealed record BattleHoldDto(
    long FleetId,
    IReadOnlyList<BattleHoldShipDto> Ships,
    IReadOnlyList<BattleHoldPartDto> Parts);

