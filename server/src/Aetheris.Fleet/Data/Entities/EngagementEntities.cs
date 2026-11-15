namespace Aetheris.Fleet.Data.Entities;

/// <summary>
/// A fleet that flies to attack another fleet and must be told when that fleet changes course
/// (task 00064).
/// </summary>
public sealed class FleetAttackWatchEntity
{
    /// <summary>Gets or sets the primary key.</summary>
    public long Id { get; set; }

    /// <summary>Gets or sets the fleet that attacks.</summary>
    public long AttackerFleetId { get; set; }

    /// <summary>Gets or sets the fleet that is attacked.</summary>
    public long TargetFleetId { get; set; }

    /// <summary>Gets or sets the plan of the attacker.</summary>
    public long FlightPlanId { get; set; }
}

/// <summary>
/// How long a player is protected from attacks after registration (task 00064).
/// </summary>
/// <remarks>
/// The moment is wall-clock UTC, because registration is wall-clock UTC. It is written the first
/// time someone tries to attack the player and is not moved when the length of the protection changes.
/// </remarks>
public sealed class PlayerProtectionEntity
{
    /// <summary>Gets or sets the player, the primary key.</summary>
    public string PlayerId { get; set; } = string.Empty;

    /// <summary>Gets or sets the UTC moment the protection ends.</summary>
    public DateTimeOffset ProtectedUntil { get; set; }
}
