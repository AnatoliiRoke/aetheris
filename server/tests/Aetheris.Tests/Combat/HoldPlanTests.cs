using Aetheris.Combat.Engine;
using Aetheris.Combat.Services;
using Aetheris.Fleet.Api;

namespace Aetheris.Tests.Combat;

/// <summary>
/// The wanted shares of the common hold that a formation carries decide who gets the drones and the
/// rounds at the start of a battle (task 00065).
/// </summary>
public sealed class HoldPlanTests
{
    private const int DronePart = 7;

    private static BattleSquadronDto Squadron(long id, long[] ships, float share) =>
        new(id, "Squadron " + id, "behavior_1", "target_rule_1", 0.5f, 0.5f, ships, [new BattleHoldShareDto("drone", DronePart, share)]);

    private static ShipHoldSpec Spec(long shipId) => new(shipId, 100, []);

    /// <summary>
    /// Two squadrons that want half of the drones each get five of ten, and the squadron of two carriers
    /// splits its five over them.
    /// </summary>
    [Fact]
    public void A_squadron_gets_its_share_of_the_drones_over_its_carriers()
    {
        HoldStack stack = new(DronePart, 10, 1d, HoldKinds.Drone);
        List<ShipHoldSpec> specs = [Spec(1), Spec(2), Spec(3)];
        HoldPreference? preference = BattleSetupService.Preference(
            [Squadron(1, [1, 2], 0.5f), Squadron(2, [3], 0.5f)],
            [stack],
            specs,
            new HashSet<long> { 1, 2, 3 });

        HoldSplit split = HoldSplitter.Split(new FleetHold([stack]), specs, preference);
        Dictionary<long, int> byShip = split.Shares.ToDictionary(share => share.ShipId, share => share.Assignments.Sum(entry => entry.Count));

        Assert.Equal(5, byShip[3]);
        Assert.Equal(5, byShip[1] + byShip[2]);
    }

    /// <summary>
    /// A ship that cannot launch drones never takes a share of them, even if its squadron wants the whole stock.
    /// </summary>
    [Fact]
    public void A_ship_that_is_not_a_carrier_gets_no_drones()
    {
        HoldStack stack = new(DronePart, 10, 1d, HoldKinds.Drone);
        List<ShipHoldSpec> specs = [Spec(1), Spec(2)];
        HoldPreference? preference = BattleSetupService.Preference(
            [Squadron(1, [1, 2], 1f)],
            [stack],
            specs,
            new HashSet<long> { 1 });

        HoldSplit split = HoldSplitter.Split(new FleetHold([stack]), specs, preference);

        Assert.Empty(split.Shares.Single(share => share.ShipId == 2).Assignments);
        Assert.Equal(10, split.Shares.Single(share => share.ShipId == 1).Assignments.Sum(entry => entry.Count));
    }

    /// <summary>
    /// A formation that names no share leaves the automatic split alone.
    /// </summary>
    [Fact]
    public void A_formation_without_shares_gives_no_preference()
    {
        BattleSquadronDto plain = new(1, "One", "behavior_1", "target_rule_1", 0.5f, 0.5f, [1], []);

        Assert.Null(BattleSetupService.Preference([plain], [new HoldStack(DronePart, 10, 1d, HoldKinds.Drone)], [Spec(1)], new HashSet<long> { 1 }));
    }
}
