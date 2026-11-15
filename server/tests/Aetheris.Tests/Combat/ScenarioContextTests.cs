using Aetheris.Combat.Engine;
using Aetheris.Combat.Services;

namespace Aetheris.Tests.Combat;

/// <summary>
/// What the rules of a scenario look at (task 00067): only the enemy that the side sees counts, and the losses and the shield are the side's own.
/// </summary>
public sealed class ScenarioContextTests
{
    private const double RadarReach = 100d;
    private const double Damage = 10d;
    private const double Rate = 1d;
    private const int OwnSide = 1;
    private const int EnemySide = 2;

    /// <summary>An enemy that is out of reach adds nothing to the force it is compared with, so the side meets no force at all.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public void An_enemy_that_is_not_seen_is_not_counted_in_the_force()
    {
        ShipState watcher = Watcher();
        ShipState near = Enemy(2, 150);
        ShipState far = Enemy(3, 4000);
        ScenarioContext seesOne = Build(watcher, near, far);
        ScenarioContext seesNone = Build(watcher, far);

        Assert.True(double.IsFinite(seesOne.ForceRatio));
        Assert.True(double.IsPositiveInfinity(seesNone.ForceRatio));
    }

    /// <summary>A second enemy that is seen lowers the ratio of the forces.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public void A_second_enemy_that_is_seen_lowers_the_ratio()
    {
        ShipState watcher = Watcher();
        ScenarioContext one = Build(watcher, Enemy(2, 150));
        ScenarioContext two = Build(watcher, Enemy(2, 150), Enemy(3, 160));

        Assert.True(two.ForceRatio < one.ForceRatio);
    }

    /// <summary>The context carries the cycle of the state.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public void The_context_carries_the_cycle()
    {
        ScenarioContext context = Build(Watcher(), Enemy(2, 150));

        Assert.Equal(0, context.CycleNumber);
        Assert.Equal(0d, context.OwnLossPercent, 9);
    }

    private static ScenarioContext Build(ShipState watcher, params ShipState[] enemies)
    {
        BattleState state = Engagement.Duel(watcher, enemies[0]) with { Ships = [watcher, .. enemies] };

        return ScenarioContextBuilder.Build(state, OwnSide, new Dictionary<long, long>(), Engagement.Settings());
    }

    private static ShipState Watcher() => Engagement.Ship(
        1,
        OwnSide,
        1,
        100,
        100,
        [
            Engagement.Module(1, ModuleKinds.Radar, Engagement.Facts(detection: RadarReach), mass: 0),
            Engagement.Module(2, ModuleKinds.Weapon, Engagement.Facts(damage: Damage, rate: Rate), mass: 0),
        ]);

    private static ShipState Enemy(long shipId, double x) => Engagement.Ship(
        shipId,
        EnemySide,
        2,
        x,
        100,
        [Engagement.Module(shipId * 10, ModuleKinds.Weapon, Engagement.Facts(damage: Damage, rate: Rate), mass: 0)]);
}
