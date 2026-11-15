using Aetheris.Combat.Engine;

namespace Aetheris.Tests.Combat;

/// <summary>
/// Debris is picked up only by a collector, only during the battle, only inside the radius and only as far as the
/// free hold takes it (task 00066).
/// </summary>
public sealed class DebrisCollectionTests
{
    private const long SourceShipId = 99;

    private static ShipState Collector(double collectSpeed, double holdFree, double x = 100)
    {
        ShipState ship = Engagement.Ship(
            1, 1, 1, x, 100,
            [Engagement.Module(1, ModuleKinds.Other, Engagement.Facts(collectSpeed: collectSpeed), mass: 0)]);

        return ship with { HoldFree = holdFree };
    }

    private static BattleState WithDebris(ShipState ship, double quantity, double massPerUnit, double x = 110)
    {
        BattleState state = Engagement.Solo(ship);

        return state with { Debris = [new DebrisState(1, new Vec3(x, 100, 0), quantity, false, SourceShipId, massPerUnit)] };
    }

    /// <summary>A collector takes as many units as its speed gives in the segment and writes what it took on the ship.</summary>
    [Fact]
    public void A_collector_picks_up_units_at_its_speed_and_keeps_the_account_per_source_ship()
    {
        SegmentResult finished = Engagement.Run(WithDebris(Collector(collectSpeed: 2, holdFree: 1000), quantity: 100, massPerUnit: 1), seconds: 10);
        ShipState ship = Engagement.Find(finished, 1);
        DebrisState piece = Assert.Single(finished.NewState.Debris);
        SalvageEntry taken = Assert.Single(ship.Salvage!);

        Assert.Equal(SourceShipId, taken.SourceShipId);
        Assert.Equal(20d, taken.Quantity, 6);
        Assert.Equal(80d, piece.Quantity, 6);
        Assert.False(piece.Collected);
        Assert.Equal(980d, ship.HoldFree, 6);
    }

    /// <summary>A piece that is picked up whole is marked and written to the log once.</summary>
    [Fact]
    public void A_piece_picked_up_whole_is_marked_collected_and_logged()
    {
        SegmentResult finished = Engagement.Run(WithDebris(Collector(collectSpeed: 5, holdFree: 1000), quantity: 12, massPerUnit: 1), seconds: 10);

        Assert.True(Assert.Single(finished.NewState.Debris).Collected);
        Assert.Equal(12d, Assert.Single(Engagement.Find(finished, 1).Salvage!).Quantity, 6);
        Assert.Equal(1, finished.Log.Count(entry => entry.Type == LogTypes.DebrisCollected));
    }

    /// <summary>A ship without a collector picks up nothing, whatever lies beside it.</summary>
    [Fact]
    public void A_ship_without_a_collector_picks_up_nothing()
    {
        ShipState plain = Engagement.Ship(1, 1, 1, 100, 100, [Engagement.Module(1, ModuleKinds.Other, Engagement.Facts(), mass: 0)]) with { HoldFree = 1000 };
        SegmentResult finished = Engagement.Run(WithDebris(plain, quantity: 100, massPerUnit: 1), seconds: 10);

        Assert.Null(Engagement.Find(finished, 1).Salvage);
        Assert.Equal(100d, Assert.Single(finished.NewState.Debris).Quantity, 6);
    }

    /// <summary>Debris outside the radius of the collector stays where it lies.</summary>
    [Fact]
    public void Debris_outside_the_radius_is_left_alone()
    {
        double radius = Engagement.Settings().DebrisCollectRadius;
        SegmentResult finished = Engagement.Run(WithDebris(Collector(collectSpeed: 2, holdFree: 1000), quantity: 100, massPerUnit: 1, x: 100 + radius + 50), seconds: 10);

        Assert.Equal(100d, Assert.Single(finished.NewState.Debris).Quantity, 6);
    }

    /// <summary>A collector takes only what the free room of its hold carries.</summary>
    [Fact]
    public void A_collector_takes_only_what_its_free_hold_carries()
    {
        SegmentResult finished = Engagement.Run(WithDebris(Collector(collectSpeed: 50, holdFree: 5), quantity: 100, massPerUnit: 2), seconds: 10);
        ShipState ship = Engagement.Find(finished, 1);

        Assert.Equal(2.5d, Assert.Single(ship.Salvage!).Quantity, 6);
        Assert.Equal(0d, ship.HoldFree, 6);
        Assert.Equal(97.5d, Assert.Single(finished.NewState.Debris).Quantity, 6);
    }

    /// <summary>The same state gives the same collection twice.</summary>
    [Fact]
    public void Two_runs_collect_the_same()
    {
        BattleState state = WithDebris(Collector(collectSpeed: 3, holdFree: 1000), quantity: 100, massPerUnit: 1);

        Assert.Equal(
            BattleJson.WriteState(Engagement.Run(state, seconds: 10).NewState),
            BattleJson.WriteState(Engagement.Run(state, seconds: 10).NewState));
    }
}
