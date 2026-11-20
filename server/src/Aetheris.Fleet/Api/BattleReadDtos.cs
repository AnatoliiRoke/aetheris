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
/// One resource the assembly of a ship paid (task 00066): what a destroyed ship leaves as debris is made of this.
/// </summary>
/// <param name="ResourceTypeId">The resource.</param>
/// <param name="Amount">How much of it the assembly paid.</param>
public sealed record BattleShipCostDto(int ResourceTypeId, long Amount);

/// <summary>
/// A ship as a battle reads it.
/// </summary>
/// <param name="ShipId">The ship.</param>
/// <param name="DesignId">The project the ship was built from.</param>
/// <param name="Cost">The sum of the resources the assembly paid.</param>
/// <param name="Modules">The stacks, hull included.</param>
/// <param name="HullPoints">The hull the ship has left after an earlier battle, or <see langword="null"/> for a whole hull.</param>
/// <param name="ArmorPoints">The armor the ship has left after an earlier battle, or <see langword="null"/> for a whole armor.</param>
/// <param name="Costs">The resources the assembly paid, by resource.</param>
/// <param name="DesignName">The name the owner gave to the project of the ship.</param>
public sealed record BattleShipDto(
    long ShipId,
    long DesignId,
    decimal Cost,
    IReadOnlyList<BattleShipModuleDto> Modules,
    double? HullPoints = null,
    double? ArmorPoints = null,
    IReadOnlyList<BattleShipCostDto>? Costs = null,
    string DesignName = "");

/// <summary>
/// The room of the hold of one ship of a fleet as a battle splits the common stock (task 00065).
/// </summary>
/// <param name="ShipId">The ship.</param>
/// <param name="Capacity">How much the hold of the ship takes, in tonnes.</param>
/// <param name="Free">The room that is left in the hold before the battle, in tonnes (task 00066: what a collector can still take).</param>
public sealed record BattleHoldShipDto(long ShipId, long Capacity, long Free = 0);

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

/// <summary>
/// A project of a player as a training battle takes it (task 00074): the stacks of its ship as a finished ship would carry them,
/// and the room of its hold. A training ship has no row of its own, so the stacks are numbered from one inside the project.
/// </summary>
/// <param name="DesignId">The project.</param>
/// <param name="Name">The name the player gave to the project.</param>
/// <param name="HullPartTypeId">The hull of the project.</param>
/// <param name="HullNameKey">The key of the name of the hull.</param>
/// <param name="ClassNameKey">The key of the name of the class of the hull.</param>
/// <param name="HoldCapacity">The room of the hold of one ship, in tonnes.</param>
/// <param name="Modules">The stacks of one ship: the hull and the parts of its slots, whole.</param>
public sealed record TrainingDesignDto(
    long DesignId,
    string Name,
    int HullPartTypeId,
    string HullNameKey,
    string ClassNameKey,
    long HoldCapacity,
    IReadOnlyList<BattleShipModuleDto> Modules);
