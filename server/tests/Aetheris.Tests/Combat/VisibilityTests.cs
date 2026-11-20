using Aetheris.Combat.Engine;

namespace Aetheris.Tests.Combat;

/// <summary>
/// The rules of what a side sees live in the engine, and the view of the players reads them from there (task 00065).
/// </summary>
public sealed class VisibilityTests
{
    /// <summary>The reach is the detection times the signature that is left after the cut.</summary>
    [Fact]
    public void The_reach_is_the_detection_times_the_signature_left_after_the_cut()
    {
        Assert.Equal(40d, Visibility.Reach(100, 0.8, 0.5, false, 0.5), 9);
    }

    /// <summary>A field of asteroids multiplies the reach.</summary>
    [Fact]
    public void A_field_of_asteroids_multiplies_the_reach()
    {
        Assert.Equal(40d * 0.5d, Visibility.Reach(100, 0.8, 0.5, true, 0.5), 9);
    }

    /// <summary>A signature cut above one never gives a negative reach.</summary>
    [Fact]
    public void The_reach_is_never_negative()
    {
        Assert.Equal(0d, Visibility.Reach(100, 1, 1.5, false, 1), 9);
    }

    /// <summary>
    /// One masking device hides a ship beyond a share of the reach, every next device removes half of what the one before it
    /// removed, and past the floor all ships are seen.
    /// </summary>
    [Theory]
    [InlineData(1, 2400, true)]
    [InlineData(1, 2600, false)]
    [InlineData(2, 1700, true)]
    [InlineData(2, 1800, false)]
    [InlineData(3, 1350, true)]
    [InlineData(3, 1400, false)]
    [InlineData(4, 1150, true)]
    [InlineData(4, 1250, false)]
    [InlineData(8, 1150, true)]
    [InlineData(8, 1250, false)]
    public void Masking_devices_stack_down_to_the_floor(int devices, double distance, bool seen)
    {
        ShipState watcher = Engagement.Ship(
            1, 1, 1, 0, 0,
            [Engagement.Module(1, ModuleKinds.Radar, Engagement.Facts(detection: 4000), mass: 0)]);
        List<ModuleState> masks = [];

        for (int i = 0; i < devices; i++)
        {
            masks.Add(Engagement.Module(10 + i, ModuleKinds.Other, Engagement.Facts(signatureCut: 0.375), mass: 0));
        }

        ShipState target = Engagement.Ship(2, 2, 2, distance, 0, masks);
        BattleState state = Engagement.Duel(watcher, target);

        HashSet<long> found = Visibility.EnemiesSeenBy(state, 1, Engagement.Settings(maskingStackFactor: 0.5, maskingFloorShare: 0.3));

        Assert.Equal(seen, found.Contains(2L));
    }

    /// <summary>A working detector of masking sees a masked ship at its share of the radar reach.</summary>
    [Theory]
    [InlineData(2900, true)]
    [InlineData(3100, false)]
    public void A_detector_of_masking_sees_masked_ships_farther(double distance, bool seen)
    {
        ShipState watcher = Engagement.Ship(
            1, 1, 1, 0, 0,
            [
                Engagement.Module(1, ModuleKinds.Radar, Engagement.Facts(detection: 4000), mass: 0),
                Engagement.Module(2, ModuleKinds.Other, Engagement.Facts(maskingDetection: 0.75), mass: 0),
            ]);
        ShipState target = Engagement.Ship(
            2, 2, 2, distance, 0,
            [Engagement.Module(3, ModuleKinds.Other, Engagement.Facts(signatureCut: 0.375), mass: 0)]);
        BattleState state = Engagement.Duel(watcher, target);

        HashSet<long> found = Visibility.EnemiesSeenBy(state, 1, Engagement.Settings(maskingStackFactor: 0.5, maskingFloorShare: 0.3));

        Assert.Equal(seen, found.Contains(2L));
    }

    /// <summary>
    /// A side sees the enemy that is inside its reach and does not see the one behind a planet or out of reach.
    /// </summary>
    [Fact]
    public void A_side_sees_only_the_enemy_inside_its_reach_and_not_behind_a_planet()
    {
        ShipState watcher = Engagement.Ship(
            1, 1, 1, 100, 100,
            [Engagement.Module(1, ModuleKinds.Radar, Engagement.Facts(detection: 100), mass: 0)]);
        ShipState near = Engagement.Ship(2, 2, 2, 150, 100, [Engagement.Module(2, ModuleKinds.Armor, Engagement.Facts(), mass: 0)]);
        ShipState far = Engagement.Ship(3, 2, 2, 400, 100, [Engagement.Module(3, ModuleKinds.Armor, Engagement.Facts(), mass: 0)]);
        ShipState hidden = Engagement.Ship(4, 2, 2, 100, 160, [Engagement.Module(4, ModuleKinds.Armor, Engagement.Facts(), mass: 0)]);
        BattleState state = Engagement.Duel(watcher, near, circles: [new FieldObject(FieldObjectKinds.Planet, new Vec3(100, 130, 0), 10)]);
        state = state with { Ships = [watcher, near, far, hidden] };

        HashSet<long> seen = Visibility.EnemiesSeenBy(state, 1, Engagement.Settings());

        Assert.Contains(2L, seen);
        Assert.DoesNotContain(3L, seen);
        Assert.DoesNotContain(4L, seen);
    }
}
