using Aetheris.Core.Configuration;
using Aetheris.Core.Players;
using Aetheris.Core.Time;
using Aetheris.Fleet.Abstractions;
using Aetheris.Fleet.Data;
using Aetheris.Fleet.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Aetheris.Fleet.Services;

/// <summary>
/// The attack rules of task 00064: a player cannot attack themselves, and a new player is protected.
/// </summary>
/// <remarks>
/// The length of the protection is the combat parameter <see cref="NewbieProtectionHoursKey"/>.
/// The fleet module cannot read the combat settings type, so the key is read here. Zero hours
/// protects nobody. The stored moment is wall-clock UTC, like registration, and it is compared
/// with <see cref="IGameClock.UtcNow"/>.
/// </remarks>
public sealed class DefaultAttackRules : IAttackRules
{
    /// <summary>The configuration key of the protection. The same key is defined by the combat module.</summary>
    public const string NewbieProtectionHoursKey = "combat.newbie_protection_hours";

    /// <summary>The protection used when the parameter is missing.</summary>
    public const int NewbieProtectionHoursFallback = 72;

    /// <summary>The shortest protection the parameter allows.</summary>
    public const int NewbieProtectionHoursMinimum = 0;

    /// <summary>The longest protection the parameter allows.</summary>
    public const int NewbieProtectionHoursMaximum = 720;

    private readonly FleetDbContext _dbContext;
    private readonly IPlayerRegistration _registration;
    private readonly IGameClock _clock;
    private readonly IGameConfig _config;

    /// <summary>
    /// Initializes a new instance of the <see cref="DefaultAttackRules"/> class.
    /// </summary>
    /// <param name="dbContext">The fleet context.</param>
    /// <param name="registration">The registration moment of a player.</param>
    /// <param name="clock">The clock. Protection uses wall-clock UTC.</param>
    /// <param name="config">The game configuration.</param>
    public DefaultAttackRules(
        FleetDbContext dbContext,
        IPlayerRegistration registration,
        IGameClock clock,
        IGameConfig config)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(registration);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(config);

        _dbContext = dbContext;
        _registration = registration;
        _clock = clock;
        _config = config;
    }

    /// <inheritdoc />
    public async Task<AttackVerdict> CanAttackAsync(
        string attackerPlayerId,
        string defenderPlayerId,
        int sectorId,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(attackerPlayerId);
        ArgumentException.ThrowIfNullOrEmpty(defenderPlayerId);

        if (string.Equals(attackerPlayerId, defenderPlayerId, StringComparison.Ordinal))
        {
            return new AttackVerdict(false, FleetErrorCodes.AttackSelf);
        }

        int hours = ProtectionHours();

        if (hours <= NewbieProtectionHoursMinimum)
        {
            return new AttackVerdict(true, null);
        }

        PlayerProtectionEntity? protection = await _dbContext.PlayerProtections
            .SingleOrDefaultAsync(entry => entry.PlayerId == defenderPlayerId, cancellationToken)
            .ConfigureAwait(false);

        if (protection is null)
        {
            DateTimeOffset registeredAt = await _registration
                .RegisteredAtAsync(defenderPlayerId, cancellationToken)
                .ConfigureAwait(false);

            protection = new PlayerProtectionEntity
            {
                PlayerId = defenderPlayerId,
                ProtectedUntil = registeredAt.AddHours(hours),
            };

            _dbContext.PlayerProtections.Add(protection);
            await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return _clock.UtcNow < protection.ProtectedUntil
            ? new AttackVerdict(false, FleetErrorCodes.AttackProtectedNewbie)
            : new AttackVerdict(true, null);
    }

    private int ProtectionHours()
    {
        string? raw = _config.GetRaw(NewbieProtectionHoursKey);

        if (string.IsNullOrWhiteSpace(raw)
            || !int.TryParse(raw, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int hours))
        {
            return NewbieProtectionHoursFallback;
        }

        if (hours < NewbieProtectionHoursMinimum)
        {
            return NewbieProtectionHoursMinimum;
        }

        return hours > NewbieProtectionHoursMaximum ? NewbieProtectionHoursMaximum : hours;
    }
}
