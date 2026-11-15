using Aetheris.Fleet.Services;

namespace Aetheris.Tests.Fleet;

/// <summary>
/// The intercept equation (task 00064): a standing target, a flying target, a target that cannot be
/// caught, and a shooter that cannot move.
/// </summary>
public sealed class InterceptCalculatorTests
{
    private const double StandingDistance = 100d;
    private const double ShooterSpeed = 10d;
    private const double StandingSeconds = 10d;
    private const double FlyingStart = 20d;
    private const double FlyingVelocity = 5d;
    private const double FlyingSeconds = 4d;
    private const double FlyingMeeting = 40d;
    private const double FleeStart = 100d;
    private const double FleeVelocity = 15d;
    private const double Tolerance = 0.001d;
    private const int MotionHours = 1;

    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// A target that stands is met at the place it stands, after the distance divided by the speed.
    /// </summary>
    [Fact]
    public void A_standing_target_is_met_where_it_stands()
    {
        UniformMotion target = FleetMotions.Stationary(new MotionPoint(StandingDistance, 0d, 0d), Now);

        InterceptSolution? meeting = InterceptCalculator.Solve(new MotionPoint(0d, 0d, 0d), ShooterSpeed, target, Now);

        Assert.NotNull(meeting);
        Assert.Equal(StandingSeconds, meeting.Seconds, Tolerance);
        Assert.Equal(StandingDistance, meeting.Point.X, Tolerance);
        Assert.Equal(0d, meeting.Point.Y, Tolerance);
        Assert.Equal(0d, meeting.Point.Z, Tolerance);
    }

    /// <summary>
    /// A target that flies in a straight line is met on that line.
    /// </summary>
    [Fact]
    public void A_flying_target_is_met_on_its_line()
    {
        UniformMotion target = new(
            new MotionPoint(FlyingStart, 0d, 0d),
            new MotionPoint(FlyingVelocity, 0d, 0d),
            Now,
            Now.AddHours(MotionHours));

        InterceptSolution? meeting = InterceptCalculator.Solve(new MotionPoint(0d, 0d, 0d), ShooterSpeed, target, Now);

        Assert.NotNull(meeting);
        Assert.Equal(FlyingSeconds, meeting.Seconds, Tolerance);
        Assert.Equal(FlyingMeeting, meeting.Point.X, Tolerance);
        Assert.Equal(0d, meeting.Point.Y, Tolerance);
    }

    /// <summary>
    /// A target that runs away faster than the shooter flies has no meeting.
    /// </summary>
    [Fact]
    public void A_target_that_is_faster_is_unreachable()
    {
        UniformMotion target = new(
            new MotionPoint(FleeStart, 0d, 0d),
            new MotionPoint(FleeVelocity, 0d, 0d),
            Now,
            Now.AddHours(MotionHours));

        Assert.Null(InterceptCalculator.Solve(new MotionPoint(0d, 0d, 0d), ShooterSpeed, target, Now));
    }

    /// <summary>
    /// A shooter that cannot move never meets the target.
    /// </summary>
    [Fact]
    public void A_shooter_without_speed_meets_nothing()
    {
        UniformMotion target = FleetMotions.Stationary(new MotionPoint(StandingDistance, 0d, 0d), Now);

        Assert.Null(InterceptCalculator.Solve(new MotionPoint(0d, 0d, 0d), 0d, target, Now));
    }
}
