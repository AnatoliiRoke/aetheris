using Aetheris.Fleet.Data.Entities;

namespace Aetheris.Fleet.Services;

/// <summary>
/// A point of uniform motion. The axes are the axes of the galaxy.
/// </summary>
/// <param name="X">The first axis.</param>
/// <param name="Y">The second axis.</param>
/// <param name="Z">The third axis.</param>
public readonly record struct MotionPoint(double X, double Y, double Z)
{
    /// <summary>Gets the square of the length.</summary>
    public double LengthSquared => (X * X) + (Y * Y) + (Z * Z);

    /// <summary>Gets the distance to another point.</summary>
    /// <param name="other">The other point.</param>
    /// <returns>The distance.</returns>
    public double DistanceTo(MotionPoint other) => (this - other).LengthSquared <= 0d
        ? 0d
        : Math.Sqrt((this - other).LengthSquared);

    /// <summary>Gets the dot product.</summary>
    /// <param name="other">The other vector.</param>
    /// <returns>The product.</returns>
    public double Dot(MotionPoint other) => (X * other.X) + (Y * other.Y) + (Z * other.Z);

    /// <summary>Subtracts two points.</summary>
    /// <param name="left">The left point.</param>
    /// <param name="right">The right point.</param>
    /// <returns>The difference.</returns>
    public static MotionPoint operator -(MotionPoint left, MotionPoint right) =>
        new(left.X - right.X, left.Y - right.Y, left.Z - right.Z);
}

/// <summary>
/// A body that moves at a constant velocity between two moments.
/// </summary>
/// <param name="Origin">The point at <see cref="StartedAt"/>.</param>
/// <param name="VelocityPerSecond">The velocity, in world units per second.</param>
/// <param name="StartedAt">The moment the motion starts.</param>
/// <param name="EndsAt">The moment the motion ends. A stationary body uses <see cref="DateTimeOffset.MaxValue"/>.</param>
public sealed record UniformMotion(
    MotionPoint Origin,
    MotionPoint VelocityPerSecond,
    DateTimeOffset StartedAt,
    DateTimeOffset EndsAt)
{
    /// <summary>
    /// The point at a moment, clamped to the window of the motion.
    /// </summary>
    /// <param name="moment">The moment.</param>
    /// <returns>The point.</returns>
    public MotionPoint At(DateTimeOffset moment)
    {
        double elapsed = (moment - StartedAt).TotalSeconds;
        double window = (EndsAt - StartedAt).TotalSeconds;

        if (elapsed < 0d)
        {
            elapsed = 0d;
        }

        if (window >= 0d && elapsed > window)
        {
            elapsed = window;
        }

        return new MotionPoint(
            Origin.X + (VelocityPerSecond.X * elapsed),
            Origin.Y + (VelocityPerSecond.Y * elapsed),
            Origin.Z + (VelocityPerSecond.Z * elapsed));
    }
}

/// <summary>
/// The point where a shooter flying at a constant speed meets a target in uniform motion.
/// </summary>
/// <param name="Point">The meeting point.</param>
/// <param name="Seconds">The time until the meeting, in seconds.</param>
public sealed record InterceptSolution(MotionPoint Point, double Seconds);

/// <summary>
/// Builds the uniform motion of a fleet from its flight row.
/// </summary>
/// <remarks>
/// Inside one system <c>PlaceOnRoute</c> keeps the coordinates of the origin and only moves the
/// orbit. An attack needs a real velocity, so the motion uses the coordinates and the times of the
/// flight row (task 00064).
/// </remarks>
public static class FleetMotions
{
    /// <summary>
    /// The motion of a fleet that is under way, in a straight line from the start of the flight to its end.
    /// </summary>
    /// <param name="flight">The flight.</param>
    /// <returns>The motion.</returns>
    public static UniformMotion FromFlight(FleetFlightEntity flight)
    {
        ArgumentNullException.ThrowIfNull(flight);

        double seconds = Math.Max(0d, (flight.ArrivesAt - flight.StartedAt).TotalSeconds);
        MotionPoint origin = new(flight.FromX, flight.FromY, flight.FromZ);
        MotionPoint destination = new(flight.ToX, flight.ToY, flight.ToZ);
        MotionPoint velocity = seconds <= 0d
            ? new MotionPoint(0d, 0d, 0d)
            : new MotionPoint(
                (destination.X - origin.X) / seconds,
                (destination.Y - origin.Y) / seconds,
                (destination.Z - origin.Z) / seconds);

        return new UniformMotion(origin, velocity, flight.StartedAt, flight.ArrivesAt);
    }

    /// <summary>
    /// A body that stays at a point. Any meeting time is inside the window.
    /// </summary>
    /// <param name="point">The point.</param>
    /// <param name="now">The moment the motion is counted from.</param>
    /// <returns>The motion.</returns>
    public static UniformMotion Stationary(MotionPoint point, DateTimeOffset now) =>
        new(point, new MotionPoint(0d, 0d, 0d), now, DateTimeOffset.MaxValue);
}

/// <summary>
/// Solves the intercept of a uniform motion (task 00064, section 9).
/// </summary>
/// <remarks>
/// The target moves as <c>P(t) = P0 + V t</c>. The shooter starts at <c>Ps</c> and flies at a
/// constant speed, so <c>|P(t) - Ps| = vs t</c>. That is the quadratic
/// <c>a t² + b t + c = 0</c>. A negative discriminant, a time outside the remaining window, or a
/// shooter that cannot move answers nothing. Positions are world units and the speed is world
/// units per second: a speed stored in light-years per hour is divided by
/// <see cref="FleetExtractionService.SecondsPerHour"/> before it is passed here.
/// </remarks>
public static class InterceptCalculator
{
    /// <summary>A coefficient small enough to treat the motion as parallel at equal speed.</summary>
    private const double TinyCoefficient = 1e-9;

    /// <summary>The factor of the linear term of the intercept quadratic.</summary>
    private const double QuadraticLinearFactor = 2d;

    /// <summary>The factor of the constant term of the discriminant.</summary>
    private const double QuadraticConstantFactor = 4d;

    /// <summary>
    /// Finds the earliest meeting of a shooter and a target.
    /// </summary>
    /// <param name="shooterPosition">Where the shooter is now.</param>
    /// <param name="shooterSpeedPerSecond">The speed of the shooter, in world units per second.</param>
    /// <param name="target">The motion of the target.</param>
    /// <param name="now">The moment the shooter leaves.</param>
    /// <returns>The meeting, or <see langword="null"/> when the shooter cannot catch the target.</returns>
    public static InterceptSolution? Solve(
        MotionPoint shooterPosition,
        double shooterSpeedPerSecond,
        UniformMotion target,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(target);

        if (shooterSpeedPerSecond <= 0d)
        {
            return null;
        }

        MotionPoint targetNow = target.At(now);
        double window = RemainingSeconds(target, now);

        if (target.VelocityPerSecond.LengthSquared <= TinyCoefficient)
        {
            double stationarySeconds = targetNow.DistanceTo(shooterPosition) / shooterSpeedPerSecond;

            return stationarySeconds <= window + TinyCoefficient
                ? new InterceptSolution(targetNow, Math.Max(0d, stationarySeconds))
                : null;
        }

        MotionPoint separation = targetNow - shooterPosition;
        double velocitySquared = target.VelocityPerSecond.LengthSquared;
        double a = velocitySquared - (shooterSpeedPerSecond * shooterSpeedPerSecond);
        double b = QuadraticLinearFactor * separation.Dot(target.VelocityPerSecond);
        double c = separation.LengthSquared;
        double? seconds = TimeOf(a, b, c);

        if (seconds is not { } meetingSeconds || meetingSeconds > window + TinyCoefficient)
        {
            return null;
        }

        double clamped = Math.Max(0d, meetingSeconds);

        return new InterceptSolution(
            new MotionPoint(
                targetNow.X + (target.VelocityPerSecond.X * clamped),
                targetNow.Y + (target.VelocityPerSecond.Y * clamped),
                targetNow.Z + (target.VelocityPerSecond.Z * clamped)),
            clamped);
    }

    /// <summary>
    /// The moment of the closest approach of two uniform motions, inside the overlap of their windows.
    /// </summary>
    /// <param name="left">The first motion.</param>
    /// <param name="right">The second motion.</param>
    /// <param name="now">The moment the approach is counted from.</param>
    /// <returns>The seconds from <paramref name="now"/>, or <see langword="null"/> when the windows do not overlap.</returns>
    public static double? ClosestApproachSeconds(UniformMotion left, UniformMotion right, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);

        double overlap = Math.Min(RemainingSeconds(left, now), RemainingSeconds(right, now));

        if (overlap < 0d)
        {
            return null;
        }

        MotionPoint relativeVelocity = left.VelocityPerSecond - right.VelocityPerSecond;
        double speedSquared = relativeVelocity.LengthSquared;

        if (speedSquared <= TinyCoefficient)
        {
            return 0d;
        }

        double time = -((left.At(now) - right.At(now)).Dot(relativeVelocity) / speedSquared);

        if (time < 0d)
        {
            return 0d;
        }

        return time > overlap ? overlap : time;
    }

    private static double RemainingSeconds(UniformMotion motion, DateTimeOffset now)
    {
        if (motion.EndsAt >= DateTimeOffset.MaxValue.AddDays(-1))
        {
            return double.MaxValue;
        }

        return (motion.EndsAt - now).TotalSeconds;
    }

    private static double? TimeOf(double a, double b, double c)
    {
        if (Math.Abs(a) <= TinyCoefficient)
        {
            if (Math.Abs(b) <= TinyCoefficient)
            {
                return c <= TinyCoefficient ? 0d : null;
            }

            double parallel = -c / b;

            return parallel > 0d ? parallel : null;
        }

        double discriminant = (b * b) - (QuadraticConstantFactor * a * c);

        if (discriminant < 0d)
        {
            return null;
        }

        double root = Math.Sqrt(discriminant);
        double first = (-b - root) / (QuadraticLinearFactor * a);
        double second = (-b + root) / (QuadraticLinearFactor * a);
        double? earliest = null;

        if (first > TinyCoefficient)
        {
            earliest = first;
        }

        if (second > TinyCoefficient && (earliest is null || second < earliest))
        {
            earliest = second;
        }

        return earliest;
    }
}
