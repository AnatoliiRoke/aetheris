using Aetheris.Combat.Engine;
using Aetheris.Combat.Services;
using Aetheris.Fleet.Api;
using Aetheris.Production.Api;

namespace Aetheris.Tests.Combat;

/// <summary>
/// The stocks of the common hold a battle splits (task 00074): the rounds are recognised by the list of the ammunition of the catalog,
/// because they are not modules of a ship and the list of the modules never holds them.
/// </summary>
public sealed class HoldStocksTests
{
    private const int RoundId = 46;
    private const int OtherPartId = 99;
    private const long RoundCount = 120;

    /// <summary>A part of the hold that the catalog lists as ammunition is a round, and any other part is not.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public void A_part_of_the_hold_that_the_catalog_lists_as_ammunition_is_a_round()
    {
        ShipCatalogDto catalog = new([], [], [], [new ShipAmmunitionDto(RoundId, 5, "kinetic", 2, 10, 0, "combat.ammunition.round_46.name")]);
        BattleHoldDto hold = new(1, [], [new BattleHoldPartDto(RoundId, RoundCount), new BattleHoldPartDto(OtherPartId, 3)]);

        (List<HoldStack> rounds, List<HoldStack> drones) = BattleSetupService.StocksOf(hold, catalog);

        HoldStack round = Assert.Single(rounds);

        Assert.Equal(RoundId, round.PartTypeId);
        Assert.Equal(RoundCount, round.Count);
        Assert.Empty(drones);
    }
}
