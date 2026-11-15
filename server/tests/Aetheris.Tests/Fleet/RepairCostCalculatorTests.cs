using Aetheris.Fleet.Configuration;
using Aetheris.Fleet.Services;

namespace Aetheris.Tests.Fleet;

/// <summary>
/// The formulas of the price and the time of a repair (task 00066).
/// </summary>
public sealed class RepairCostCalculatorTests
{
    private static FleetSettings Settings() => new()
    {
        RepairBase = 0.05m,
        RepairHullWeight = 0.35m,
        RepairModuleWeight = 0.60m,
        RepairTimeBase = 0.05m,
        RepairTimeWeight = 0.40m,
    };

    /// <summary>The lost share is one minus what is left of the hull and the armor together.</summary>
    [Fact]
    public void The_lost_defense_share_counts_the_hull_and_the_armor_together()
    {
        Assert.Equal(0.5m, RepairCostCalculator.LostDefenseShare(hull: 50, hullMax: 100, armor: 50, armorMax: 100));
        Assert.Equal(0.25m, RepairCostCalculator.LostDefenseShare(hull: 100, hullMax: 100, armor: 50, armorMax: 100));
        Assert.Equal(0m, RepairCostCalculator.LostDefenseShare(hull: 100, hullMax: 100, armor: 100, armorMax: 100));
        Assert.Equal(1m, RepairCostCalculator.LostDefenseShare(hull: 0, hullMax: 100, armor: 0, armorMax: 100));
    }

    /// <summary>A ship without hull and armor to count loses nothing, and a value above its whole is capped.</summary>
    [Fact]
    public void The_lost_defense_share_is_bounded()
    {
        Assert.Equal(0m, RepairCostCalculator.LostDefenseShare(0, 0, 0, 0));
        Assert.Equal(0m, RepairCostCalculator.LostDefenseShare(hull: 500, hullMax: 100, armor: 0, armorMax: 0));
    }

    /// <summary>The share of the parts is the mass replaced over the mass of all the parts.</summary>
    [Fact]
    public void The_lost_module_share_is_the_replaced_mass_over_the_whole_mass()
    {
        Assert.Equal(0.25m, RepairCostCalculator.LostModuleShare(replacedMass: 5m, totalMass: 20m));
        Assert.Equal(0m, RepairCostCalculator.LostModuleShare(replacedMass: 5m, totalMass: 0m));
        Assert.Equal(1m, RepairCostCalculator.LostModuleShare(replacedMass: 50m, totalMass: 20m));
    }

    /// <summary>The cost is the base plus the weights of what was lost.</summary>
    [Fact]
    public void The_cost_factor_is_the_base_plus_the_weights_of_the_losses()
    {
        Assert.Equal(0.05m + (0.35m * 0.5m) + (0.60m * 0.25m), RepairCostCalculator.CostFactor(Settings(), lostDefense: 0.5m, lostModules: 0.25m));
        Assert.Equal(0.05m, RepairCostCalculator.CostFactor(Settings(), 0m, 0m));
    }

    /// <summary>The time is the share of the assembly time that is the base plus the weight of the loss, rounded up.</summary>
    [Fact]
    public void The_time_is_a_share_of_the_assembly_time()
    {
        decimal lost = RepairCostCalculator.LostShare(0.5m, 0.5m);

        Assert.Equal(0.75m, lost);
        Assert.Equal((long)decimal.Ceiling(2000m * (0.05m + 0.40m)), RepairCostCalculator.Seconds(Settings(), assemblySeconds: 2000, lostShare: 1m));
        Assert.Equal((long)decimal.Ceiling(1000m * (0.05m + (0.40m * 0.75m))), RepairCostCalculator.Seconds(Settings(), 1000, lost));
        Assert.Equal(1L, RepairCostCalculator.Seconds(Settings(), 0, 0m));
    }
}
