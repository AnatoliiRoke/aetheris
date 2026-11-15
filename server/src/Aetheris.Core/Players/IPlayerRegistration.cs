namespace Aetheris.Core.Players;

/// <summary>
/// The moment an account was registered, as the modules may know it.
/// </summary>
/// <remarks>
/// The account row lives in the host. A module reads the moment through this contract and never
/// through the tables of the accounts (documentation/tech/08, rule 5). The moment is wall-clock
/// UTC, the same clock the account was written with.
/// </remarks>
public interface IPlayerRegistration
{
    /// <summary>
    /// Gets the UTC moment the player registered.
    /// </summary>
    /// <param name="playerId">The player.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The moment. A player without a profile answers the current UTC moment.</returns>
    Task<DateTimeOffset> RegisteredAtAsync(string playerId, CancellationToken cancellationToken);
}
