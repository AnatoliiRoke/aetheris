namespace Aetheris.Fleet.Api;

/// <summary>
/// What the battle left of the copies of one stack of parts on a ship (task 00066).
/// </summary>
/// <param name="StackId">The stack: the identifier of its row on the ship.</param>
/// <param name="CopyPercents">The condition of every copy of the stack in per cent, from zero to one hundred; a copy that is gone counts zero.</param>
public sealed record BattleStackResult(long StackId, IReadOnlyList<int> CopyPercents);

/// <summary>
/// What the battle left of one ship (task 00066).
/// </summary>
/// <param name="ShipId">The ship.</param>
/// <param name="Destroyed">Whether the ship is gone for good.</param>
/// <param name="Hull">The hull left.</param>
/// <param name="HullMax">The hull of a whole ship.</param>
/// <param name="Armor">The armor left.</param>
/// <param name="ArmorMax">The armor of a whole ship.</param>
/// <param name="Stacks">The stacks of the parts that are not the hull, with what is left of their copies.</param>
public sealed record BattleShipResult(
    long ShipId,
    bool Destroyed,
    double Hull,
    double HullMax,
    double Armor,
    double ArmorMax,
    IReadOnlyList<BattleStackResult> Stacks);

/// <summary>
/// How many parts of one kind a surviving ship carries in its hold after the battle (task 00066).
/// </summary>
/// <param name="ShipId">The ship.</param>
/// <param name="PartTypeId">The part: a round or a drone.</param>
/// <param name="Quantity">How many.</param>
public sealed record BattleHoldResult(long ShipId, int PartTypeId, long Quantity);

/// <summary>
/// What a collector of a ship picked up from the debris of a destroyed ship (task 00066).
/// </summary>
/// <param name="CollectorShipId">The ship whose hold takes it.</param>
/// <param name="SourceShipId">The destroyed ship the debris came from.</param>
/// <param name="Quantity">The units picked up: a share of the units the assembly of the destroyed ship paid.</param>
public sealed record BattleSalvageResult(long CollectorShipId, long SourceShipId, double Quantity);

/// <summary>
/// The end of a battle as the fleet module writes it (task 00066): the ships, the holds and the salvage of every fleet
/// that was in the battle.
/// </summary>
/// <param name="BattleId">The battle.</param>
/// <param name="FleetIds">The fleets that were in the battle.</param>
/// <param name="Ships">What is left of every ship that was in the battle.</param>
/// <param name="HoldPartTypeIds">The parts the battle splits over the ships: rounds and drones. Their rows in the holds of the fleets are written again from <paramref name="Holds"/>.</param>
/// <param name="Holds">What every surviving ship carries of those parts.</param>
/// <param name="Salvage">What the collectors picked up.</param>
public sealed record BattleResult(
    long BattleId,
    IReadOnlyCollection<long> FleetIds,
    IReadOnlyList<BattleShipResult> Ships,
    IReadOnlyCollection<int> HoldPartTypeIds,
    IReadOnlyList<BattleHoldResult> Holds,
    IReadOnlyList<BattleSalvageResult> Salvage);

/// <summary>
/// Ships of one project that a player lost in a battle (task 00066).
/// </summary>
/// <param name="DesignId">The project.</param>
/// <param name="DesignName">The name of the project, as the player gave it.</param>
/// <param name="HullPartTypeId">The hull of the project, which names its class.</param>
/// <param name="Count">How many ships.</param>
/// <param name="Crew">How many inhabitants of the crews died with them.</param>
public sealed record BattleLossLine(long DesignId, string DesignName, int HullPartTypeId, int Count, long Crew);

/// <summary>
/// A ship that survived a battle with damage (task 00066).
/// </summary>
/// <param name="ShipId">The ship.</param>
/// <param name="DesignId">The project.</param>
/// <param name="DesignName">The name of the project, as the player gave it.</param>
/// <param name="HullPartTypeId">The hull of the project, which names its class.</param>
/// <param name="HullPercent">The hull left in per cent of a whole hull.</param>
/// <param name="ModulesDestroyed">How many parts of the ship are destroyed.</param>
public sealed record BattleDamagedShip(long ShipId, long DesignId, string DesignName, int HullPartTypeId, int HullPercent, int ModulesDestroyed);

/// <summary>
/// A resource the collectors of a player put into the holds (task 00066).
/// </summary>
/// <param name="ResourceTypeId">The resource.</param>
/// <param name="Amount">How much of it the holds took.</param>
public sealed record BattleDebrisLine(int ResourceTypeId, long Amount);

/// <summary>
/// What the battle did to the ships and fleets of one player (task 00066).
/// </summary>
/// <param name="PlayerId">The player.</param>
/// <param name="Losses">The ships lost, by project.</param>
/// <param name="Damaged">The ships that survived with damage.</param>
/// <param name="Debris">What the collectors of the player took.</param>
/// <param name="FleetsLost">The fleets that are gone because every ship of them was destroyed.</param>
public sealed record BattlePlayerConsequences(
    string PlayerId,
    IReadOnlyList<BattleLossLine> Losses,
    IReadOnlyList<BattleDamagedShip> Damaged,
    IReadOnlyList<BattleDebrisLine> Debris,
    IReadOnlyList<long> FleetsLost);

/// <summary>
/// What the battle did to the players (task 00066).
/// </summary>
/// <param name="Players">One row per player that had a ship in the battle.</param>
public sealed record BattleConsequences(IReadOnlyList<BattlePlayerConsequences> Players);
