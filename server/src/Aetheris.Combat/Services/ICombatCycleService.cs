namespace Aetheris.Combat.Services;

/// <summary>
/// Starts a battle and ends its phases (task 00065).
/// </summary>
public interface ICombatCycleService
{
    /// <summary>
    /// Builds the state of a new battle from its fleets, puts it into deployment and plans the end of that phase.
    /// </summary>
    /// <param name="battleId">The battle.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A task that completes when the phase is planned.</returns>
    Task StartAsync(long battleId, CancellationToken cancellationToken);
}
