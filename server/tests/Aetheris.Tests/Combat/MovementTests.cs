using Aetheris.Combat.Engine;

namespace Aetheris.Tests.Combat;

/// <summary>Approach closes on a visible target. A ship that sees nothing does not fire (task 00063).</summary>
public sealed class MovementTests
{
    [Fact]
    public void Approach_moves_toward_the_visible_target()
    {
        ShipState left = Engagement.Ship(
            1, 1, 1, 100, 100,
            [
                Engagement.Module(1, ModuleKinds.Radar, Engagement.Facts(detection: 1000), mass: 0),
                Engagement.Module(2, ModuleKinds.Engine, Engagement.Facts(speed: 10), mass: 0),
                Engagement.Module(3, ModuleKinds.Weapon, Engagement.Facts(range: 50), mass: 0, integrity: 10),
            ]);
        ShipState right = Engagement.Ship(
            2, 2, 2, 180, 100,
            [Engagement.Module(4, ModuleKinds.Armor, Engagement.Facts(), mass: 0)]);
        SegmentResult finished = Engagement.Run(Engagement.Duel(left, right, BehaviorLogics.Approach));
        ShipState after = Engagement.Find(finished, 1);

        Assert.True(after.Position.X > 109);
        Assert.True(after.Position.X < 112);
    }

    [Fact]
    public void An_unseen_target_is_not_fired_at()
    {
        ShipState left = Engagement.Ship(
            1, 1, 1, 100, 100,
            [Engagement.Module(2, ModuleKinds.Weapon, Engagement.Facts(damage: 100, rate: 1, range: 100, damageKind: DamageKinds.Energy), mass: 0)]);
        ShipState right = Engagement.Ship(
            2, 2, 2, 110, 100,
            [Engagement.Module(3, ModuleKinds.Armor, Engagement.Facts(), mass: 0)]);
        SegmentResult finished = Engagement.Run(Engagement.Duel(left, right));

        Assert.Equal(1000, Engagement.Find(finished, 2).Hull);
        Assert.Equal(0, Engagement.Shots(finished));
    }

    private const double ReferencePush = 100;
    private const double ReferenceMass = 1000;
    private const double ReferenceSpeed = 20;

    private static double StepOf(double push, double mass)
    {
        ShipState left = Engagement.Ship(
            1, 1, 1, 100, 100,
            [
                Engagement.Module(1, ModuleKinds.Radar, Engagement.Facts(detection: 10000), mass: 0),
                Engagement.Module(2, ModuleKinds.Engine, Engagement.Facts(drivePush: push), mass: 0),
                Engagement.Module(3, ModuleKinds.Weapon, Engagement.Facts(range: 50), mass: 0, integrity: 10),
            ]);
        left = left with { Mass = mass };
        ShipState right = Engagement.Ship(
            2, 2, 2, 5000, 100,
            [Engagement.Module(4, ModuleKinds.Armor, Engagement.Facts(), mass: 0)]);
        CombatSettings settings = Engagement.Settings(speedReferencePush: ReferencePush, speedReferenceMass: ReferenceMass, speedReferenceSpeed: ReferenceSpeed);
        SegmentResult finished = Engagement.Run(Engagement.Duel(left, right, BehaviorLogics.Approach), settings, seconds: 1);

        return Engagement.Find(finished, 1).Position.X - 100;
    }

    /// <summary>A ship at the reference point of the speed moves at the reference speed: the push over the mass moves it the way it does in a flight (task 00074).</summary>
    [Fact]
    public void A_ship_at_the_reference_point_moves_at_the_reference_speed()
    {
        Assert.Equal(ReferenceSpeed, StepOf(ReferencePush, ReferenceMass), 3);
    }

    /// <summary>The speed grows as the square root of the push over the mass: four times the push is twice the speed, four times the mass is half of it.</summary>
    [Fact]
    public void The_speed_grows_as_the_square_root_of_the_push_over_the_mass()
    {
        Assert.Equal(2 * ReferenceSpeed, StepOf(4 * ReferencePush, ReferenceMass), 3);
        Assert.Equal(ReferenceSpeed / 2, StepOf(ReferencePush, 4 * ReferenceMass), 3);
    }

    /// <summary>A ship with no push, or in a game with no reference point, does not move: the old speed of the modules is all it has.</summary>
    [Fact]
    public void A_ship_with_no_push_does_not_move()
    {
        Assert.Equal(0, StepOf(0, ReferenceMass), 3);
    }
}
