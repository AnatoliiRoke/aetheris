using Aetheris.Combat.Api;
using Aetheris.Combat.Engine;
using Aetheris.Combat.Services;

namespace Aetheris.Tests.Combat;

/// <summary>
/// The log of a cycle says who did what (task 00074): an own ship by its project and squadron, the module by its name, and nothing private of the other side.
/// </summary>
public sealed class BattleLogLabelTests
{
    private const int OwnSide = 1;
    private const long OwnShip = 1;
    private const long EnemyShip = 2;
    private const long ModuleId = 7;
    private const int PartTypeId = 55;

    /// <summary>An own ship is named by its project and the name of its squadron, the other side only by its class and the number of its squadron.</summary>
    [Fact]
    public void A_line_of_the_log_names_the_own_ship_by_its_project_and_hides_what_is_private_on_the_other_side()
    {
        ShipState own = Engagement.Ship(OwnShip, OwnSide, 1, 100, 100, [Engagement.Module(ModuleId, ModuleKinds.Weapon, Engagement.Facts(), mass: 0) with { PartTypeId = PartTypeId }], hullGroupId: 3);
        ShipState enemy = Engagement.Ship(EnemyShip, 2, 2, 150, 100, [Engagement.Module(8, ModuleKinds.Armor, Engagement.Facts(), mass: 0)], hullGroupId: 4);
        BattleState state = Engagement.Duel(own, enemy);
        LogLabels labels = new(
            new Dictionary<int, string> { [1] = "Молот", [2] = "Таємниця" },
            new Dictionary<long, string> { [OwnShip] = "Левіафан" },
            new Dictionary<int, string> { [3] = "class.frigate", [4] = "class.cruiser" },
            new Dictionary<int, string> { [PartTypeId] = "module.weapon" });
        BattleLogEntry[] log =
        [
            new(10, LogTypes.ModuleDestroyed, 2, 1, OwnShip, ModuleId, 0, 0, 0, 0, 0, 0, 0),
            new(11, LogTypes.ShipDestroyed, 1, 2, EnemyShip, 0, 0, 0, 0, 0, 0, 0, 0),
            new(12, LogTypes.FireSummary, 1, 2, 0, 0, 0, 0, 3, 2, 0, 0, 0),
        ];

        BattleSegmentDto segment = BattleViewBuilder.BuildSegment(OwnSide, state, state, [], log, "continue", 0, Engagement.Settings(), labels);

        BattleLogLineDto module = segment.Log[0];

        Assert.Equal("module.weapon", module.ModuleNameKey);
        Assert.Equal(new BattleLogActorDto(true, 1, 1, "Молот", "Левіафан", "class.frigate"), module.Ship);

        BattleLogLineDto destroyed = segment.Log.Single(line => line.Type == LogTypes.ShipDestroyed);

        Assert.False(destroyed.Ship!.Own);
        Assert.Null(destroyed.Ship.ProjectName);
        Assert.Null(destroyed.Ship.SquadronName);
        Assert.Equal("class.cruiser", destroyed.Ship.ClassNameKey);
        Assert.Equal(1, destroyed.Ship.SquadronNumber);
    }
}
