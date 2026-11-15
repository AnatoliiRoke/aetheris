using Aetheris.Combat.Engine;

namespace Aetheris.Tests.Combat;

/// <summary>
/// A squadron that keeps its distance never holds a distance at which it loses the target from
/// sight (task 00063, the first report of the simulator).
/// </summary>
public sealed class KeepDistanceTests
{
    /// <summary>
    /// The weapons reach 100, the detection 110, and the target is small: its signature of 0.6
    /// cuts the sight to 66. The distance held is a share of 66, not of 100, so the target stays
    /// in sight and the shooter goes on firing for the whole segment.
    /// </summary>
    [Fact]
    public void The_distance_kept_stays_inside_the_sight_of_the_squadron()
    {
        ShipState shooter = Engagement.Ship(
            1, 1, 1, 100, 100,
            [
                Engagement.Module(1, ModuleKinds.Radar, Engagement.Facts(detection: 110), mass: 0),
                Engagement.Module(2, ModuleKinds.Engine, Engagement.Facts(speed: 10), mass: 0),
                Engagement.Module(3, ModuleKinds.Weapon, Engagement.Facts(damage: 1, rate: 1, range: 100, damageKind: DamageKinds.Energy), mass: 0, integrity: 10),
            ]);
        ShipState target = Engagement.Ship(
            2, 2, 2, 160, 100,
            [Engagement.Module(4, ModuleKinds.Armor, Engagement.Facts(), mass: 0)],
            signature: 0.6);
        SegmentResult finished = Engagement.Run(
            Engagement.Duel(shooter, target, BehaviorLogics.KeepDistance),
            seconds: 20);
        ShipState after = Engagement.Find(finished, 1);
        ShipState hit = Engagement.Find(finished, 2);
        double distance = Math.Abs(hit.Position.X - after.Position.X);

        Assert.True(distance < 66, $"The shooter held {distance}, outside the sight of 66.");
        Assert.True(Engagement.Shots(finished) >= 15, $"The shooter fired {Engagement.Shots(finished)} times in 20 seconds.");
    }
}
