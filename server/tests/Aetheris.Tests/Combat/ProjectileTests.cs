using Aetheris.Combat.Engine;

namespace Aetheris.Tests.Combat;

/// <summary>A shot that arrives after the target is gone misses, and a missile can be stopped (task 00063).</summary>
public sealed class ProjectileTests
{
    [Fact]
    public void A_shot_at_a_dead_target_misses()
    {
        ShipState shooter = Engagement.Ship(
            1, 1, 1, 100, 100,
            [
                Engagement.Module(1, ModuleKinds.Radar, Engagement.Facts(detection: 1000), mass: 0),
                Engagement.Module(2, ModuleKinds.Weapon, Engagement.Facts(damage: 5000, rate: 1, range: 200, damageKind: DamageKinds.Energy), mass: 0),
                Engagement.Module(3, ModuleKinds.Weapon, Engagement.Facts(damage: 10, rate: 1, range: 200, flightSpeed: 1, damageKind: DamageKinds.Kinetic), mass: 0),
            ]);
        ShipState target = Engagement.Ship(
            2, 2, 2, 110, 100,
            [Engagement.Module(4, ModuleKinds.Armor, Engagement.Facts(), mass: 0)],
            hull: 100);
        SegmentResult finished = Engagement.Run(Engagement.Duel(shooter, target));

        Assert.True(Engagement.Find(finished, 2).Destroyed);
        Assert.Equal(2, Engagement.Shots(finished));
        Assert.Equal(1, Engagement.Hits(finished));
    }

    [Fact]
    public void An_anti_missile_system_stops_a_missile()
    {
        ShipState shooter = Engagement.Ship(
            1, 1, 1, 100, 100,
            [
                Engagement.Module(1, ModuleKinds.Radar, Engagement.Facts(detection: 1000), mass: 0),
                Engagement.Module(2, ModuleKinds.Weapon, Engagement.Facts(damage: 100, rate: 1, range: 200, damageKind: DamageKinds.Missile), mass: 0),
            ]);
        ShipState target = Engagement.Ship(
            2, 2, 2, 110, 100,
            [Engagement.Module(3, ModuleKinds.AntiMissile, Engagement.Facts(antiMissileChance: 1), mass: 0)]);
        SegmentResult finished = Engagement.Run(Engagement.Duel(shooter, target));

        Assert.Equal(1000, Engagement.Find(finished, 2).Hull);
        Assert.Equal(1, Engagement.Shots(finished));
        Assert.Equal(0, Engagement.Hits(finished));
    }

    /// <summary>One working anti-missile system of a squadron gives every missile at the squadron the chance of the setting.</summary>
    [Fact]
    public void An_anti_missile_system_covers_the_whole_squadron_with_the_chance_of_the_setting()
    {
        ShipState shooter = Engagement.Ship(
            1, 1, 1, 100, 100,
            [
                Engagement.Module(1, ModuleKinds.Radar, Engagement.Facts(detection: 1000), mass: 0),
                Engagement.Module(2, ModuleKinds.Weapon, Engagement.Facts(damage: 100, rate: 1, range: 200, damageKind: DamageKinds.Missile), mass: 0),
            ]);
        ShipState bare = Engagement.Ship(2, 2, 2, 110, 100, [Engagement.Module(3, ModuleKinds.Armor, Engagement.Facts(), mass: 0)]);
        ShipState guard = Engagement.Ship(3, 2, 2, 112, 100, [Engagement.Module(4, ModuleKinds.AntiMissile, Engagement.Facts(), mass: 0)]);
        BattleState state = Engagement.Duel(shooter, bare);
        state = state with
        {
            Ships = [shooter, bare, guard],
            Squadrons = [state.Squadrons[0], new SquadronState(2, 2, "b", [2, 3], Engagement.Order())],
        };
        SegmentResult finished = Engagement.Run(state, Engagement.Settings(antiMissileChance: 1));

        Assert.Equal(1000, Engagement.Find(finished, 2).Hull);
        Assert.Equal(1000, Engagement.Find(finished, 3).Hull);
        Assert.Equal(0, Engagement.Hits(finished));
    }

    /// <summary>A squadron without an anti-missile system gets no protection from the setting.</summary>
    [Fact]
    public void Without_an_anti_missile_system_the_setting_protects_nobody()
    {
        ShipState shooter = Engagement.Ship(
            1, 1, 1, 100, 100,
            [
                Engagement.Module(1, ModuleKinds.Radar, Engagement.Facts(detection: 1000), mass: 0),
                Engagement.Module(2, ModuleKinds.Weapon, Engagement.Facts(damage: 100, rate: 1, range: 200, damageKind: DamageKinds.Missile), mass: 0),
            ]);
        ShipState target = Engagement.Ship(2, 2, 2, 110, 100, [Engagement.Module(3, ModuleKinds.Armor, Engagement.Facts(), mass: 0)]);
        SegmentResult finished = Engagement.Run(Engagement.Duel(shooter, target), Engagement.Settings(antiMissileChance: 1));

        Assert.Equal(1, Engagement.Hits(finished));
    }

    /// <summary>A launcher fires its salvo once in a cycle, a gun fires on every turn of its rate.</summary>
    [Fact]
    public void A_launcher_fires_one_salvo_per_cycle()
    {
        ShipState launcher = Engagement.Ship(
            1, 1, 1, 100, 100,
            [
                Engagement.Module(1, ModuleKinds.Radar, Engagement.Facts(detection: 1000), mass: 0),
                Engagement.Module(2, ModuleKinds.Weapon, Engagement.Facts(damage: 1, rate: 3, range: 200, damageKind: DamageKinds.Missile, launcherSize: 3), mass: 0),
            ]);
        ShipState target = Engagement.Ship(2, 2, 2, 110, 100, [Engagement.Module(3, ModuleKinds.Armor, Engagement.Facts(), mass: 0)]);
        SegmentResult finished = Engagement.Run(Engagement.Duel(launcher, target), seconds: 10);

        Assert.Equal(3, Engagement.Shots(finished));
    }
}
