namespace Aetheris.Fleet.Data.Entities;

/// <summary>
/// A battle formation of a fleet (task 00071): a named set of squadrons, their deployment and the
/// wanted split of the hold. A fleet holds one formation or several, and exactly one of them is
/// the default that a battle applies on its own.
/// </summary>
/// <remarks>
/// The word «formation» in the code is taken by the assembly of the fleet itself, so the settings
/// for a battle are called battle formations and live in tables with the prefix
/// <c>fleet_battle_</c>.
/// </remarks>
public sealed class FleetBattleFormationEntity
{
    /// <summary>Gets or sets the primary key.</summary>
    public long Id { get; set; }

    /// <summary>Gets or sets the fleet the formation belongs to.</summary>
    public long FleetId { get; set; }

    /// <summary>Gets or sets the name the player gave.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the place of the formation in the list of the fleet, from one.</summary>
    public short Position { get; set; }

    /// <summary>Gets or sets a value indicating whether a battle applies this formation on its own.</summary>
    public bool IsDefault { get; set; }

    /// <summary>Gets or sets the moment the formation was made.</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Gets or sets the moment the formation was changed last.</summary>
    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>Gets or sets the version that guards a save against a stale copy of the formation.</summary>
    public int Version { get; set; } = 1;

    /// <summary>Gets or sets the squadrons of the formation.</summary>
    public List<FleetBattleSquadronEntity> SquadronIds { get; set; } = [];
}

/// <summary>
/// A squadron of a battle formation: the ships that act together in a battle.
/// </summary>
public sealed class FleetBattleSquadronEntity
{
    /// <summary>Gets or sets the primary key.</summary>
    public long Id { get; set; }

    /// <summary>Gets or sets the formation the squadron belongs to.</summary>
    public long FormationId { get; set; }

    /// <summary>Gets or sets the name the player gave.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the place of the squadron in the formation, from one.</summary>
    public short Position { get; set; }

    /// <summary>Gets or sets the neutral code of the behavior of the squadron, from the references of the battles.</summary>
    public string BehaviorCode { get; set; } = string.Empty;

    /// <summary>Gets or sets the neutral code of the rule of the targets, from the references of the battles.</summary>
    public string TargetRuleCode { get; set; } = string.Empty;

    /// <summary>Gets or sets the share of the width of the deployment zone, from zero to one.</summary>
    public float DeployX { get; set; }

    /// <summary>Gets or sets the share of the depth of the deployment zone, from zero to one. Zero is the own edge.</summary>
    public float DeployY { get; set; }

    /// <summary>Gets or sets the ships of the squadron.</summary>
    public List<FleetBattleSquadronShipEntity> ShipIds { get; set; } = [];

    /// <summary>Gets or sets the wanted shares of the common stock of the hold.</summary>
    public List<FleetBattleHoldShareEntity> HoldShareIds { get; set; } = [];
}

/// <summary>
/// A ship in a squadron of a battle formation. A ship is in exactly one squadron of a formation.
/// </summary>
public sealed class FleetBattleSquadronShipEntity
{
    /// <summary>Gets or sets the squadron.</summary>
    public long SquadronId { get; set; }

    /// <summary>Gets or sets the formation of the squadron, kept so a ship cannot stand in two squadrons of one formation.</summary>
    public long FormationId { get; set; }

    /// <summary>Gets or sets the ship.</summary>
    public long ShipId { get; set; }
}

/// <summary>
/// The wanted share of the common stock of the hold of the fleet that goes to a squadron.
/// </summary>
public sealed class FleetBattleHoldShareEntity
{
    /// <summary>Gets or sets the squadron.</summary>
    public long SquadronId { get; set; }

    /// <summary>Gets or sets the kind of the stock, one of <see cref="BattleHoldKinds"/>.</summary>
    public string CargoKind { get; set; } = string.Empty;

    /// <summary>Gets or sets the part of the stock: a drone or a round.</summary>
    public int PartTypeId { get; set; }

    /// <summary>Gets or sets the share of the stock, from zero to one.</summary>
    public float Share { get; set; }
}

/// <summary>
/// The kinds of the stock of a hold that a formation splits. They are logical codes, not numbers of the balance.
/// </summary>
public static class BattleHoldKinds
{
    /// <summary>A drone.</summary>
    public const string Drone = "drone";

    /// <summary>A round of a weapon.</summary>
    public const string Ammunition = "ammo";

    /// <summary>Every kind a share may name.</summary>
    public static readonly IReadOnlyList<string> All = [Drone, Ammunition];
}
