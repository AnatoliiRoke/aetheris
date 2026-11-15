using Aetheris.Core.Players;
using Aetheris.Core.Time;
using Aetheris.Host.Data;
using Microsoft.EntityFrameworkCore;

namespace Aetheris.Host.Auth;

/// <summary>
/// Reads the registration moment of an account for the modules.
/// </summary>
public sealed class PlayerRegistrationReader : IPlayerRegistration
{
    private readonly AetherisDbContext _dbContext;
    private readonly IGameClock _clock;

    /// <summary>
    /// Initializes a new instance of the <see cref="PlayerRegistrationReader"/> class.
    /// </summary>
    /// <param name="dbContext">The context of the host.</param>
    /// <param name="clock">The clock, used when the account has no profile.</param>
    public PlayerRegistrationReader(AetherisDbContext dbContext, IGameClock clock)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(clock);

        _dbContext = dbContext;
        _clock = clock;
    }

    /// <inheritdoc />
    public async Task<DateTimeOffset> RegisteredAtAsync(string playerId, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(playerId);

        DateTimeOffset? registeredAt = await _dbContext.PlayerProfiles.AsNoTracking()
            .Where(profile => profile.UserId == playerId)
            .Select(profile => (DateTimeOffset?)profile.RegisteredAt)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return registeredAt ?? _clock.UtcNow;
    }
}
