using System.Text.Json;

namespace Aetheris.Tests.Fleet;

/// <summary>
/// What the view of a battle gives the screen about the own ships (task 00069): the maxima for the bars, the class of the
/// hull, the reach of the radar and of the weapon for the circles and the fog, and the drones of the hold.
/// </summary>
public sealed partial class BattleStartTests
{
    /// <summary>The own ship of the view carries the numbers the screen needs to draw its bars and its circles.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task The_view_of_an_own_ship_carries_the_maxima_the_ranges_and_the_class()
    {
        (long battleId, Ship attacker, _) = await OpenBattleAsync(maxCycles: 3);

        JsonElement view = await ReadBattleAsync(attacker.Owner, battleId);
        JsonElement ship = view.GetProperty("my_squadrons")[0].GetProperty("ships")[0];

        Assert.True(ship.GetProperty("shield_max").GetDouble() >= ship.GetProperty("shield").GetDouble());
        Assert.True(ship.GetProperty("armor_max").GetDouble() >= ship.GetProperty("armor").GetDouble());
        Assert.True(ship.GetProperty("hull_group_id").GetInt32() > 0);
        Assert.True(ship.GetProperty("radar_range").GetDouble() > 0);
        Assert.True(ship.GetProperty("weapon_range").GetDouble() > 0);
        Assert.True(ship.GetProperty("is_carrier").ValueKind is JsonValueKind.True or JsonValueKind.False);
        Assert.Equal(JsonValueKind.Object, ship.GetProperty("drones").ValueKind);
    }
}
