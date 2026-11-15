namespace Aetheris.Combat.Data.Entities;

/// <summary>The states of a battle. They are logical codes.</summary>
public static class BattleStates
{
    /// <summary>The battle is being fought.</summary>
    public const string Active = "active";

    /// <summary>The battle is over.</summary>
    public const string Finished = "finished";
}

/// <summary>The phases of a battle. They are logical codes.</summary>
public static class BattlePhases
{
    /// <summary>The fleets take their places.</summary>
    public const string Deploy = "deploy";

    /// <summary>The players give orders.</summary>
    public const string Orders = "orders";

    /// <summary>The segment is counted.</summary>
    public const string Resolve = "resolve";

    /// <summary>The battle is over.</summary>
    public const string Finished = "finished";
}

/// <summary>The roles of a side. They are logical codes.</summary>
public static class BattleRoles
{
    /// <summary>The side that opened the battle.</summary>
    public const string Attacker = "attacker";

    /// <summary>The side that was attacked.</summary>
    public const string Defender = "defender";
}

/// <summary>
/// A battle at a point of a sector (task 00064).
/// </summary>
public sealed class CombatBattleEntity
{
    /// <summary>Gets or sets the primary key.</summary>
    public long Id { get; set; }

    /// <summary>Gets or sets the sector.</summary>
    public long SectorId { get; set; }

    /// <summary>Gets or sets a value indicating whether the battle is a training battle (task 00074): nothing it does is kept in the game.</summary>
    public bool IsTraining { get; set; }

    /// <summary>Gets or sets the first axis of the battle in the galaxy.</summary>
    public double X { get; set; }

    /// <summary>Gets or sets the second axis of the battle in the galaxy.</summary>
    public double Y { get; set; }

    /// <summary>Gets or sets the third axis of the battle in the galaxy.</summary>
    public double Z { get; set; }

    /// <summary>Gets or sets the seed of the battle.</summary>
    public long Seed { get; set; }

    /// <summary>Gets or sets the state, one of <see cref="BattleStates"/>.</summary>
    public string State { get; set; } = BattleStates.Active;

    /// <summary>Gets or sets the cycle. Deployment starts at zero.</summary>
    public int Cycle { get; set; }

    /// <summary>Gets or sets the phase, one of <see cref="BattlePhases"/>.</summary>
    public string Phase { get; set; } = BattlePhases.Deploy;

    /// <summary>Gets or sets the moment of game time the phase ends.</summary>
    public DateTimeOffset PhaseEndsAt { get; set; }

    /// <summary>Gets or sets the version of the row.</summary>
    public int Version { get; set; } = 1;

    /// <summary>Gets or sets the moment of game time the battle was opened.</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Gets or sets the moment of game time the battle ended, or <see langword="null"/>.</summary>
    public DateTimeOffset? FinishedAt { get; set; }
}

/// <summary>
/// One side of a battle (task 00064).
/// </summary>
public sealed class CombatSideEntity
{
    /// <summary>Gets or sets the primary key.</summary>
    public long Id { get; set; }

    /// <summary>Gets or sets the battle.</summary>
    public long BattleId { get; set; }

    /// <summary>Gets or sets the role, one of <see cref="BattleRoles"/>.</summary>
    public string Role { get; set; } = BattleRoles.Attacker;

    /// <summary>Gets or sets the deployment zone as a document.</summary>
    public string ZoneJson { get; set; } = "{}";

    /// <summary>Gets or sets whether the side won, or <see langword="null"/> while the battle lasts.</summary>
    public bool? Winner { get; set; }
}

/// <summary>
/// A fleet that is in a battle (task 00064).
/// </summary>
public sealed class CombatFleetEntity
{
    /// <summary>Gets or sets the primary key.</summary>
    public long Id { get; set; }

    /// <summary>Gets or sets the battle.</summary>
    public long BattleId { get; set; }

    /// <summary>Gets or sets the side.</summary>
    public long SideId { get; set; }

    /// <summary>Gets or sets the fleet.</summary>
    public long FleetId { get; set; }

    /// <summary>Gets or sets the owner of the fleet.</summary>
    public string PlayerId { get; set; } = string.Empty;

    /// <summary>Gets or sets the cycle the fleet enters on. Reinforcement enters on the next cycle.</summary>
    public int EnteredCycle { get; set; }

    /// <summary>Gets or sets the cycle the fleet left on, or <see langword="null"/> while it stays.</summary>
    public int? LeftCycle { get; set; }

    /// <summary>Gets or sets whether the player has given the orders of this cycle.</summary>
    public bool Ready { get; set; }

    /// <summary>Gets or sets the moment of the last order, or <see langword="null"/>.</summary>
    public DateTimeOffset? LastOrderAt { get; set; }

    /// <summary>
    /// Gets or sets the angle of the direction the fleet flew in, in radians, or <see langword="null"/> for the fleets
    /// that opened the battle or joined without a direction. A fleet that joins later enters at the edge it came from.
    /// </summary>
    public double? ApproachBearing { get; set; }
}

/// <summary>
/// A planet or an asteroid field copied onto the field of a battle (task 00064).
/// </summary>
public sealed class CombatFieldObjectEntity
{
    /// <summary>Gets or sets the primary key.</summary>
    public long Id { get; set; }

    /// <summary>Gets or sets the battle.</summary>
    public long BattleId { get; set; }

    /// <summary>Gets or sets the kind of the object.</summary>
    public string Kind { get; set; } = string.Empty;

    /// <summary>Gets or sets the first axis on the field.</summary>
    public double X { get; set; }

    /// <summary>Gets or sets the second axis on the field.</summary>
    public double Y { get; set; }

    /// <summary>Gets or sets the third axis on the field. The engine keeps it even though the table sketch omitted it.</summary>
    public double Z { get; set; }

    /// <summary>Gets or sets the radius. An asteroid field has none, so it is zero.</summary>
    public double Radius { get; set; }

    /// <summary>Gets or sets the celestial object, or <see langword="null"/>.</summary>
    public long? BodyRef { get; set; }
}
