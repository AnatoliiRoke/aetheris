using Aetheris.Combat.Engine;

namespace Aetheris.Combat.Services;

/// <summary>
/// What the module of the consequences of a battle does when a battle ends (task 00066): the repair,
/// the debris, the report. The battle calls it in the transaction that finishes the battle.
/// </summary>
public interface ICombatResultSink
{
    /// <summary>
    /// Applies the end of a battle.
    /// </summary>
    /// <param name="battleId">The battle.</param>
    /// <param name="finalState">The state after the last segment.</param>
    /// <param name="outcome">How the battle ended.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A task that completes when the consequences are staged.</returns>
    Task ApplyAsync(long battleId, BattleState finalState, BattleOutcome outcome, CancellationToken cancellationToken);
}

/// <summary>
/// The sink of the battles until the consequences exist: it does nothing, so a battle ends and its
/// fleets leave it, and the task of the consequences replaces this class.
/// </summary>
public sealed class NoConsequencesSink : ICombatResultSink
{
    /// <inheritdoc />
    public Task ApplyAsync(long battleId, BattleState finalState, BattleOutcome outcome, CancellationToken cancellationToken) =>
        Task.CompletedTask;
}

/// <summary>
/// Tells the players of a battle that something changed in it (task 00065): the start, a new phase, a
/// new segment, the end. The payload holds no data about what a side does not see.
/// </summary>
public interface ICombatNotifier
{
    /// <summary>
    /// Sends an event to the players.
    /// </summary>
    /// <param name="playerIds">The players of the battle.</param>
    /// <param name="type">The type of the event: <c>combat.started</c>, <c>combat.phase_changed</c>, <c>combat.segment_ready</c> or <c>combat.finished</c>.</param>
    /// <param name="payload">The document of the event.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A task that completes when the event is handed over.</returns>
    Task NotifyAsync(IReadOnlyCollection<string> playerIds, string type, string payload, CancellationToken cancellationToken);
}

/// <summary>
/// The notifier of the battles until the server has a channel that sends an event to chosen players: the
/// players read the battle again when they open it or poll the list of the active battles.
/// </summary>
public sealed class SilentCombatNotifier : ICombatNotifier
{
    /// <inheritdoc />
    public Task NotifyAsync(IReadOnlyCollection<string> playerIds, string type, string payload, CancellationToken cancellationToken) =>
        Task.CompletedTask;
}
