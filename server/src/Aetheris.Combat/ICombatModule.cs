using Aetheris.Fleet.Abstractions;

namespace Aetheris.Combat;

/// <summary>
/// The public contract of the Combat module (task 00062).
/// </summary>
/// <remarks>
/// Modules communicate only through public interfaces. This module keeps its own reference
/// rows and does not read another module.
/// </remarks>
public interface ICombatModule
{
    /// <summary>
    /// Gets the module name, used in logs and diagnostics.
    /// </summary>
    string ModuleName { get; }

    /// <summary>
    /// Writes the reference rows that are still missing. A repeated call leaves a row that is
    /// already there.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A task that completes when the rows are in place.</returns>
    Task EnsureAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Opens a battle where two fleets meet, or joins one that already covers the meeting (task 00064).
    /// </summary>
    /// <param name="request">The meeting.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The battle.</returns>
    Task<long> CreateBattleAsync(CreateBattleRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Finds the active battle of a fleet (task 00064).
    /// </summary>
    /// <param name="fleetId">The fleet.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The battle, or <see langword="null"/>.</returns>
    Task<long?> FindBattleOfFleetAsync(long fleetId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Joins a fleet to a battle (task 00064).
    /// </summary>
    /// <param name="battleId">The battle.</param>
    /// <param name="fleetId">The fleet.</param>
    /// <param name="approach">The direction the fleet flies in, or <see langword="null"/> to enter at the zone of its side.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>Whether the fleet is in the battle.</returns>
    Task<bool> JoinBattleAsync(long battleId, long fleetId, BattleApproach? approach, CancellationToken cancellationToken = default);
}
