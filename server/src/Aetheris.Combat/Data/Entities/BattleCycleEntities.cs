namespace Aetheris.Combat.Data.Entities;

/// <summary>
/// A squadron of a side in a battle (task 00065): the ships that act together, with the behavior and
/// the rule of the targets they were given, and the place they stand at when the deployment ends.
/// </summary>
public sealed class CombatSquadronEntity
{
    /// <summary>Gets or sets the primary key.</summary>
    public long Id { get; set; }

    /// <summary>Gets or sets the battle.</summary>
    public long BattleId { get; set; }

    /// <summary>Gets or sets the side.</summary>
    public long SideId { get; set; }

    /// <summary>Gets or sets the fleet the squadron comes from.</summary>
    public long FleetId { get; set; }

    /// <summary>Gets or sets the name the owner gave.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the neutral code of the behavior.</summary>
    public string BehaviorCode { get; set; } = string.Empty;

    /// <summary>Gets or sets the neutral code of the rule of the targets.</summary>
    public string TargetRuleCode { get; set; } = string.Empty;

    /// <summary>Gets or sets the place along the zone of the side, from zero to one.</summary>
    public float DeployX { get; set; }

    /// <summary>Gets or sets the place across the zone of the side, from zero to one. Zero is the own edge.</summary>
    public float DeployY { get; set; }

    /// <summary>
    /// Gets or sets the squadron of the battle formation of the fleet this squadron was made from, so a rule of a scenario
    /// that names a squadron of the formation finds it in the battle (task 00067).
    /// </summary>
    public long? FormationSquadronId { get; set; }

    /// <summary>Gets or sets the ships of the squadron.</summary>
    public long[] ShipIds { get; set; } = [];
}

/// <summary>
/// The order of a squadron for one cycle (task 00065). The orders are secret: only the own side reads them.
/// </summary>
public sealed class CombatOrderEntity
{
    /// <summary>Gets or sets the primary key.</summary>
    public long Id { get; set; }

    /// <summary>Gets or sets the battle.</summary>
    public long BattleId { get; set; }

    /// <summary>Gets or sets the cycle the order is for.</summary>
    public int Cycle { get; set; }

    /// <summary>Gets or sets the squadron.</summary>
    public long SquadronId { get; set; }

    /// <summary>Gets or sets the order as the document the engine reads.</summary>
    public string OrderJson { get; set; } = string.Empty;

    /// <summary>Gets or sets the moment the order was given.</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Gets or sets the player who gave the order.</summary>
    public string PlayerId { get; set; } = string.Empty;
}

/// <summary>
/// The state of a battle at the start of a cycle, compressed (task 00065). Every cycle is kept, so a
/// segment can be looked at again and counted again from its start.
/// </summary>
public sealed class CombatStateEntity
{
    /// <summary>Gets or sets the battle.</summary>
    public long BattleId { get; set; }

    /// <summary>Gets or sets the cycle.</summary>
    public int Cycle { get; set; }

    /// <summary>Gets or sets the document of the state, compressed.</summary>
    public byte[] StateCompressed { get; set; } = [];
}

/// <summary>
/// What a segment of a cycle did: the tracks, the log and how it ended (task 00065).
/// </summary>
public sealed class CombatSegmentEntity
{
    /// <summary>Gets or sets the battle.</summary>
    public long BattleId { get; set; }

    /// <summary>Gets or sets the cycle.</summary>
    public int Cycle { get; set; }

    /// <summary>Gets or sets the tracks of the squadrons.</summary>
    public string TracksJson { get; set; } = "[]";

    /// <summary>Gets or sets the log of the segment.</summary>
    public string LogJson { get; set; } = "[]";

    /// <summary>Gets or sets how the segment ended, one of the kinds of the outcome.</summary>
    public string Outcome { get; set; } = string.Empty;
}

/// <summary>
/// What a ship carries into a battle: the rounds and the drones that came out of the split of the hold (task 00065).
/// </summary>
public sealed class CombatShipHoldEntity
{
    /// <summary>Gets or sets the battle.</summary>
    public long BattleId { get; set; }

    /// <summary>Gets or sets the ship.</summary>
    public long ShipId { get; set; }

    /// <summary>Gets or sets the kind of the stack, one of the kinds of the hold.</summary>
    public string Kind { get; set; } = string.Empty;

    /// <summary>Gets or sets the part.</summary>
    public int PartTypeId { get; set; }

    /// <summary>Gets or sets how many the ship carries.</summary>
    public long Quantity { get; set; }
}
