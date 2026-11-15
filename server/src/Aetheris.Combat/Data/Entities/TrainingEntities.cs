namespace Aetheris.Combat.Data.Entities;

/// <summary>The states of a training session. They are logical codes.</summary>
public static class TrainingStates
{
    /// <summary>The training battle is being fought.</summary>
    public const string Active = "active";

    /// <summary>The training battle is over and its summary is kept.</summary>
    public const string Finished = "finished";
}

/// <summary>
/// The training battle of a player (task 00074): the setup he asked for, the fleets that were made from it, and the summary after the
/// battle. A player has one session; a new one replaces it. The ships and the fleets of the session exist only in this row: no table of
/// the fleets or of the stock ever sees them.
/// </summary>
public sealed class CombatTrainingSessionEntity
{
    /// <summary>Gets or sets the primary key.</summary>
    public long Id { get; set; }

    /// <summary>Gets or sets the player the session belongs to.</summary>
    public string PlayerId { get; set; } = string.Empty;

    /// <summary>Gets or sets the state, one of <see cref="TrainingStates"/>.</summary>
    public string State { get; set; } = TrainingStates.Active;

    /// <summary>Gets or sets the seed the enemy was made from, so a repeat makes the same enemy.</summary>
    public long Seed { get; set; }

    /// <summary>Gets or sets what the player asked for, as a document.</summary>
    public string SetupJson { get; set; } = string.Empty;

    /// <summary>Gets or sets the fleets, ships, formations and holds that were made from the setup, as a document.</summary>
    public string SnapshotJson { get; set; } = string.Empty;

    /// <summary>Gets or sets the summary of the finished battle, as a document, or <see langword="null"/>.</summary>
    public string? SummaryJson { get; set; }

    /// <summary>Gets or sets the battle of the session, or <see langword="null"/> before the battle is created.</summary>
    public long? BattleId { get; set; }

    /// <summary>Gets or sets when the session was made.</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Gets or sets the moment an untouched session is removed.</summary>
    public DateTimeOffset ExpiresAt { get; set; }
}
