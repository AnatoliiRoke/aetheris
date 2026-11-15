using Aetheris.Fleet.Data;
using Aetheris.Fleet.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Aetheris.Fleet.Services;

/// <summary>
/// Recomputes the meetings of the fleets that attack a fleet whose course changed (task 00064).
/// </summary>
public sealed class PursuitService
{
    /// <summary>The event that says a fleet changed its course.</summary>
    public const string PlanChangedEventType = "fleet.plan_changed";

    private readonly FleetDbContext _dbContext;
    private readonly AttackOrderService _attacks;
    private readonly EngagementPauseService _pause;

    /// <summary>
    /// Initializes a new instance of the <see cref="PursuitService"/> class.
    /// </summary>
    /// <param name="dbContext">The fleet context.</param>
    /// <param name="attacks">The courses of the attacks.</param>
    /// <param name="pause">Stops an attack that can no longer be flown.</param>
    public PursuitService(FleetDbContext dbContext, AttackOrderService attacks, EngagementPauseService pause)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(attacks);
        ArgumentNullException.ThrowIfNull(pause);

        _dbContext = dbContext;
        _attacks = attacks;
        _pause = pause;
    }

    /// <summary>
    /// Recomputes every attack aimed at a fleet.
    /// </summary>
    /// <param name="targetFleetId">The fleet whose course changed.</param>
    /// <param name="now">The moment.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A task that completes when the meetings are recomputed.</returns>
    public async Task RecomputeAsync(long targetFleetId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        List<FleetAttackWatchEntity> watches = await _dbContext.AttackWatches
            .Where(entry => entry.TargetFleetId == targetFleetId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (FleetAttackWatchEntity watch in watches)
        {
            FleetEntity? attacker = await _dbContext.Fleets
                .SingleOrDefaultAsync(entry => entry.Id == watch.AttackerFleetId, cancellationToken)
                .ConfigureAwait(false);
            FlightPlanEntity? plan = await _dbContext.FlightPlans
                .Include(entry => entry.OrderIds)
                .SingleOrDefaultAsync(entry => entry.Id == watch.FlightPlanId, cancellationToken)
                .ConfigureAwait(false);

            if (attacker is null || plan is null || attacker.StateCode == FleetStates.InCombat)
            {
                _dbContext.AttackWatches.Remove(watch);

                continue;
            }

            FlightPlanOrderEntity? order = plan.OrderIds
                .Where(entry => entry.TypeCode == FlightOrderTypes.Attack && entry.Position == plan.CurrentPosition)
                .FirstOrDefault();

            if (order is null)
            {
                _dbContext.AttackWatches.Remove(watch);

                continue;
            }

            AttackCourse course = await _attacks.CourseAsync(attacker, order, now, cancellationToken).ConfigureAwait(false);

            if (!course.Ready || course.Destination is null)
            {
                await _attacks.RescheduleAsync(attacker.Id, course, cancellationToken).ConfigureAwait(false);
                await _pause.PauseWithReasonAsync(
                    attacker,
                    course.BlockCode ?? FleetErrorCodes.Unreachable,
                    now,
                    cancellationToken).ConfigureAwait(false);

                continue;
            }

            FleetFlightEntity? flight = await _dbContext.FleetFlights
                .SingleOrDefaultAsync(entry => entry.FleetId == attacker.Id, cancellationToken)
                .ConfigureAwait(false);

            if (flight is not null)
            {
                flight.ToSectorId = course.Destination.SectorId;
                flight.ToSystemId = course.Destination.SystemId;
                flight.ToObjectId = course.Destination.ObjectId;
                flight.ToPlanetId = course.Destination.PlanetId;
                flight.ToOrbit = course.Destination.Orbit;
                flight.ToX = course.Destination.X;
                flight.ToY = course.Destination.Y;
                flight.ToZ = course.Destination.Z;
                flight.Distance = course.Distance;
                flight.Speed = course.SpeedPerHour;
                flight.ArrivesAt = course.MeetAt;
            }

            await _attacks.RescheduleAsync(attacker.Id, course, cancellationToken).ConfigureAwait(false);
        }
    }
}

/// <summary>
/// The body of the event that a fleet changed its course.
/// </summary>
/// <param name="FleetId">The fleet.</param>
public sealed record PlanChangedPayload(long FleetId);
