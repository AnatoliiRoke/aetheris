using System.Globalization;
using System.Text.Json;
using Aetheris.Core.Errors;
using Aetheris.Core.Scheduling;
using Aetheris.Core.Time;
using Aetheris.Fleet.Abstractions;
using Aetheris.Fleet.Data;
using Aetheris.Fleet.Data.Entities;
using Aetheris.World.Api;
using Microsoft.EntityFrameworkCore;

namespace Aetheris.Fleet.Services;

/// <summary>
/// The course of an order of attack (task 00064).
/// </summary>
/// <remarks>
/// The meeting is a straight line in the coordinates of the galaxy. An ordinary flight asks the
/// world for a lane; an attack does not, because the intercept equation is that straight line.
/// The pre-execute fuel sum does not include an attack: the fuel of the leg is burned when the
/// order begins, the same way a flight burns it.
/// </remarks>
public sealed class AttackOrderService
{
    /// <summary>The event of the meeting.</summary>
    public const string ContactEventType = "fleet.attack_contact";

    /// <summary>How far a scheduled meeting may be early and still count as the meeting.</summary>
    public const double ContactSlackSeconds = 1d;

    private static readonly JsonSerializerOptions ParameterOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private readonly FleetDbContext _dbContext;
    private readonly FleetFlightService _flights;
    private readonly FleetSpeedService _speeds;
    private readonly FleetSightService _sight;
    private readonly IAttackRules _rules;
    private readonly IBattleStart _battles;
    private readonly IEventScheduler _scheduler;
    private readonly IGameClock _clock;

    /// <summary>
    /// Initializes a new instance of the <see cref="AttackOrderService"/> class.
    /// </summary>
    /// <param name="dbContext">The fleet context.</param>
    /// <param name="flights">The places of the fleets.</param>
    /// <param name="speeds">The speeds of the fleets.</param>
    /// <param name="sight">Whether a fleet is visible.</param>
    /// <param name="rules">The rules of an attack.</param>
    /// <param name="battles">The open battles.</param>
    /// <param name="scheduler">The event scheduler.</param>
    /// <param name="clock">The game clock.</param>
    public AttackOrderService(
        FleetDbContext dbContext,
        FleetFlightService flights,
        FleetSpeedService speeds,
        FleetSightService sight,
        IAttackRules rules,
        IBattleStart battles,
        IEventScheduler scheduler,
        IGameClock clock)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(flights);
        ArgumentNullException.ThrowIfNull(speeds);
        ArgumentNullException.ThrowIfNull(sight);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(battles);
        ArgumentNullException.ThrowIfNull(scheduler);
        ArgumentNullException.ThrowIfNull(clock);

        _dbContext = dbContext;
        _flights = flights;
        _speeds = speeds;
        _sight = sight;
        _rules = rules;
        _battles = battles;
        _scheduler = scheduler;
        _clock = clock;
    }

    /// <summary>
    /// The key that keeps two meetings of the same pair from being pending together.
    /// </summary>
    /// <param name="attackerFleetId">The attacker.</param>
    /// <param name="targetFleetId">The target.</param>
    /// <returns>The key.</returns>
    public static string ContactDedupe(long attackerFleetId, long targetFleetId) =>
        "attack:"
        + attackerFleetId.ToString(CultureInfo.InvariantCulture)
        + ":"
        + targetFleetId.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// Refuses an attack the player cannot give: the target is invisible, or the rules forbid it.
    /// </summary>
    /// <param name="attacker">The fleet of the plan.</param>
    /// <param name="parameters">The parameters of the order.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A task that completes when the order is allowed.</returns>
    /// <exception cref="GameException">The attack is refused.</exception>
    public async Task EnsureComposableAsync(FleetEntity attacker, string parameters, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(attacker);

        (FleetEntity target, _) = await RequireTargetAsync(attacker, parameters, cancellationToken).ConfigureAwait(false);
        _ = target;
    }

    /// <summary>
    /// Counts the meeting of an attack.
    /// </summary>
    /// <param name="attacker">The attacker. Its current flight, when it has one, is the place it leaves from.</param>
    /// <param name="order">The order of attack.</param>
    /// <param name="now">The moment the course is counted at.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The course. <see cref="AttackCourse.Ready"/> is false when the order must stop.</returns>
    public async Task<AttackCourse> CourseAsync(
        FleetEntity attacker,
        FlightPlanOrderEntity order,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(attacker);
        ArgumentNullException.ThrowIfNull(order);

        AttackParameterBody? body = Read(order.Parameters);

        if (body is null || body.TargetFleetId <= 0)
        {
            return AttackCourse.Stop(FleetErrorCodes.LostTarget);
        }

        FleetEntity? target = await _dbContext.Fleets.AsNoTracking()
            .SingleOrDefaultAsync(fleet => fleet.Id == body.TargetFleetId, cancellationToken)
            .ConfigureAwait(false);

        if (target is null || !string.Equals(target.PlayerId, body.TargetPlayerId, StringComparison.Ordinal))
        {
            return AttackCourse.Stop(FleetErrorCodes.LostTarget);
        }

        FleetFlightEntity? attackerFlight = await _dbContext.FleetFlights.AsNoTracking()
            .SingleOrDefaultAsync(flight => flight.FleetId == attacker.Id, cancellationToken)
            .ConfigureAwait(false);
        FleetFlightEntity? targetFlight = await _dbContext.FleetFlights.AsNoTracking()
            .SingleOrDefaultAsync(flight => flight.FleetId == target.Id, cancellationToken)
            .ConfigureAwait(false);

        MotionPoint shooter = await PositionAsync(attacker, attackerFlight, now, cancellationToken).ConfigureAwait(false);
        MotionPoint targetPoint = await PositionAsync(target, targetFlight, now, cancellationToken).ConfigureAwait(false);

        if (!await _sight.SeesAsync(attacker.PlayerId, target, targetPoint, cancellationToken).ConfigureAwait(false))
        {
            return AttackCourse.Stop(FleetErrorCodes.LostTarget);
        }

        AttackVerdict verdict = await _rules
            .CanAttackAsync(attacker.PlayerId, target.PlayerId, target.SectorId, cancellationToken)
            .ConfigureAwait(false);

        if (!verdict.Allowed)
        {
            return AttackCourse.Stop(verdict.ReasonCode ?? FleetErrorCodes.LostTarget);
        }

        UniformMotion targetMotion = await TargetMotionAsync(target, targetFlight, targetPoint, now, cancellationToken)
            .ConfigureAwait(false);
        WorldPlaceDto origin = Place(attacker, shooter);
        WorldPlaceDto aim = Place(target, targetMotion.At(now));
        bool inSystem = origin.SystemId is { } systemId && systemId == aim.SystemId;
        FleetSpeeds speeds = await _speeds.ReadAsync(attacker.Id, cancellationToken).ConfigureAwait(false);
        decimal speed = inSystem ? speeds.Normal.Current : speeds.NormalOpenSpace.Current;

        if (speed <= 0m)
        {
            return AttackCourse.Stop(FleetErrorCodes.FlightNoDrive);
        }

        double speedPerSecond = (double)speed / FleetExtractionService.SecondsPerHour;
        InterceptSolution? solution = InterceptCalculator.Solve(shooter, speedPerSecond, targetMotion, now);

        if (solution is null)
        {
            return AttackCourse.Stop(FleetErrorCodes.Unreachable);
        }

        WorldPlaceDto destination = new(
            target.SectorId,
            target.SystemId,
            null,
            null,
            null,
            string.Empty,
            null,
            solution.Point.X,
            solution.Point.Y,
            solution.Point.Z);
        double distance = shooter.DistanceTo(solution.Point);
        long seconds = FleetSpeedService.FlightSeconds(distance, speed);

        return new AttackCourse(
            true,
            null,
            target.Id,
            origin,
            destination,
            distance,
            speed,
            seconds,
            now.AddSeconds(seconds),
            solution.Point.X - shooter.X,
            solution.Point.Y - shooter.Y,
            solution.Point.Z - shooter.Z);
    }

    /// <summary>
    /// Plans the meeting and remembers the pair, so a change of the target's course is recomputed.
    /// </summary>
    /// <param name="attacker">The attacker.</param>
    /// <param name="plan">The plan of the attacker.</param>
    /// <param name="course">The course. It must be ready.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A task that completes when the meeting is planned.</returns>
    public async Task ArmAsync(
        FleetEntity attacker,
        FlightPlanEntity plan,
        AttackCourse course,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(attacker);
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(course);

        if (!course.Ready || course.Destination is null)
        {
            return;
        }

        FleetAttackWatchEntity? watch = await _dbContext.AttackWatches
            .SingleOrDefaultAsync(
                entry => entry.AttackerFleetId == attacker.Id && entry.TargetFleetId == course.TargetFleetId,
                cancellationToken)
            .ConfigureAwait(false);

        if (watch is null)
        {
            _dbContext.AttackWatches.Add(new FleetAttackWatchEntity
            {
                AttackerFleetId = attacker.Id,
                TargetFleetId = course.TargetFleetId,
                FlightPlanId = plan.Id,
            });
        }
        else
        {
            watch.FlightPlanId = plan.Id;
        }

        await ScheduleContactAsync(attacker.Id, course, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Cancels the pending meeting of a pair and plans it again.
    /// </summary>
    /// <param name="attackerFleetId">The attacker.</param>
    /// <param name="course">The new course.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A task that completes when the meeting is planned again.</returns>
    public async Task RescheduleAsync(long attackerFleetId, AttackCourse course, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(course);

        await _scheduler
            .CancelPendingAsync(ContactDedupe(attackerFleetId, course.TargetFleetId), cancellationToken)
            .ConfigureAwait(false);

        if (course.Ready)
        {
            await ScheduleContactAsync(attackerFleetId, course, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Reads the fleet an order of attack names.
    /// </summary>
    /// <param name="parameters">The parameters of the order.</param>
    /// <returns>The body, or <see langword="null"/> when the document is not an attack.</returns>
    public static AttackParameterBody? Read(string? parameters)
    {
        if (string.IsNullOrWhiteSpace(parameters))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<AttackParameterBody>(parameters, ParameterOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private async Task<(FleetEntity Target, AttackParameterBody Body)> RequireTargetAsync(
        FleetEntity attacker,
        string parameters,
        CancellationToken cancellationToken)
    {
        AttackParameterBody? body = Read(parameters);

        if (body is null || body.TargetFleetId <= 0 || string.IsNullOrEmpty(body.TargetPlayerId))
        {
            throw new GameException(FleetErrorCodes.AttackTargetNotVisible, "The fleet to attack is not visible.");
        }

        FleetEntity? target = await _dbContext.Fleets.AsNoTracking()
            .SingleOrDefaultAsync(fleet => fleet.Id == body.TargetFleetId, cancellationToken)
            .ConfigureAwait(false);

        if (target is null || !string.Equals(target.PlayerId, body.TargetPlayerId, StringComparison.Ordinal))
        {
            throw new GameException(FleetErrorCodes.AttackTargetNotVisible, "The fleet to attack is not visible.");
        }

        FleetFlightEntity? targetFlight = await _dbContext.FleetFlights.AsNoTracking()
            .SingleOrDefaultAsync(flight => flight.FleetId == target.Id, cancellationToken)
            .ConfigureAwait(false);
        MotionPoint targetPoint = await PositionAsync(target, targetFlight, _clock.GameNow, cancellationToken).ConfigureAwait(false);

        if (!await _sight.SeesAsync(attacker.PlayerId, target, targetPoint, cancellationToken).ConfigureAwait(false))
        {
            throw new GameException(FleetErrorCodes.AttackTargetNotVisible, "The fleet to attack is not visible.");
        }

        AttackVerdict verdict = await _rules
            .CanAttackAsync(attacker.PlayerId, target.PlayerId, target.SectorId, cancellationToken)
            .ConfigureAwait(false);

        if (!verdict.Allowed)
        {
            throw new GameException(verdict.ReasonCode ?? FleetErrorCodes.AttackTargetNotVisible, "The attack is not allowed.");
        }

        return (target, body);
    }

    private async Task<UniformMotion> TargetMotionAsync(
        FleetEntity target,
        FleetFlightEntity? targetFlight,
        MotionPoint targetPoint,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<ActiveBattlePlace> battles = await _battles
            .FindActiveBattlesAsync([target.Id], cancellationToken)
            .ConfigureAwait(false);
        ActiveBattlePlace? battle = battles.FirstOrDefault(entry => entry.FleetId == target.Id);

        if (battle is not null)
        {
            return FleetMotions.Stationary(new MotionPoint(battle.X, battle.Y, battle.Z), now);
        }

        return targetFlight is null
            ? FleetMotions.Stationary(targetPoint, now)
            : FleetMotions.FromFlight(targetFlight);
    }

    private async Task ScheduleContactAsync(long attackerFleetId, AttackCourse course, CancellationToken cancellationToken)
    {
        WorldPlaceDto destination = course.Destination!;
        AttackContactPayload payload = new(
            attackerFleetId,
            course.TargetFleetId,
            destination.X,
            destination.Y,
            destination.Z,
            destination.SectorId,
            course.ApproachX,
            course.ApproachY,
            course.ApproachZ);

        await _scheduler.ScheduleAsync(
            new ScheduledEventRequest(
                destination.SectorId,
                ContactEventType,
                course.MeetAt,
                JsonSerializer.Serialize(payload),
                ContactDedupe(attackerFleetId, course.TargetFleetId)),
            cancellationToken).ConfigureAwait(false);
    }

    private async Task<MotionPoint> PositionAsync(
        FleetEntity fleet,
        FleetFlightEntity? flight,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (flight is not null)
        {
            return FleetMotions.FromFlight(flight).At(now);
        }

        WorldPlaceDto? place = await _flights.CurrentPlaceAsync(fleet, null, now, cancellationToken).ConfigureAwait(false);

        return place is null
            ? new MotionPoint(fleet.PositionX ?? 0d, fleet.PositionY ?? 0d, fleet.PositionZ ?? 0d)
            : new MotionPoint(place.X, place.Y, place.Z);
    }

    private static WorldPlaceDto Place(FleetEntity fleet, MotionPoint point) =>
        new(
            fleet.SectorId,
            fleet.SystemId,
            fleet.ObjectId,
            fleet.PlanetId > 0 ? fleet.PlanetId : null,
            fleet.Orbit,
            string.Empty,
            null,
            point.X,
            point.Y,
            point.Z);
}

/// <summary>
/// The course of one attack.
/// </summary>
/// <param name="Ready">Whether the attacker can fly the course.</param>
/// <param name="BlockCode">Why the course stopped, or <see langword="null"/>.</param>
/// <param name="TargetFleetId">The target.</param>
/// <param name="Origin">Where the attacker leaves from.</param>
/// <param name="Destination">Where the attacker arrives.</param>
/// <param name="Distance">The straight-line distance.</param>
/// <param name="SpeedPerHour">The speed, in light-years per hour.</param>
/// <param name="Seconds">The time of the flight, in game seconds.</param>
/// <param name="MeetAt">The moment of the meeting.</param>
/// <param name="ApproachX">The first axis of the direction of the flight.</param>
/// <param name="ApproachY">The second axis of the direction of the flight.</param>
/// <param name="ApproachZ">The third axis of the direction of the flight.</param>
public sealed record AttackCourse(
    bool Ready,
    string? BlockCode,
    long TargetFleetId,
    WorldPlaceDto? Origin,
    WorldPlaceDto? Destination,
    double Distance,
    decimal SpeedPerHour,
    long Seconds,
    DateTimeOffset MeetAt,
    double ApproachX,
    double ApproachY,
    double ApproachZ)
{
    /// <summary>
    /// A course that stops the order.
    /// </summary>
    /// <param name="code">The reason.</param>
    /// <returns>The course.</returns>
    public static AttackCourse Stop(string code) =>
        new(false, code, 0, null, null, 0d, 0m, 0, default, 0d, 0d, 0d);
}

/// <summary>
/// The parameters of an order of attack.
/// </summary>
public sealed class AttackParameterBody
{
    /// <summary>Gets or sets the fleet to attack.</summary>
    public long TargetFleetId { get; set; }

    /// <summary>Gets or sets the owner of that fleet.</summary>
    public string? TargetPlayerId { get; set; }
}

/// <summary>
/// The body of the event of a meeting.
/// </summary>
/// <param name="AttackerFleetId">The attacker.</param>
/// <param name="TargetFleetId">The target.</param>
/// <param name="X">The first axis of the meeting.</param>
/// <param name="Y">The second axis of the meeting.</param>
/// <param name="Z">The third axis of the meeting.</param>
/// <param name="SectorId">The sector of the meeting.</param>
/// <param name="ApproachX">The first axis of the direction the attacker flew in.</param>
/// <param name="ApproachY">The second axis of the direction the attacker flew in.</param>
/// <param name="ApproachZ">The third axis of the direction the attacker flew in.</param>
public sealed record AttackContactPayload(
    long AttackerFleetId,
    long TargetFleetId,
    double X,
    double Y,
    double Z,
    int SectorId,
    double ApproachX = 0d,
    double ApproachY = 0d,
    double ApproachZ = 0d);
