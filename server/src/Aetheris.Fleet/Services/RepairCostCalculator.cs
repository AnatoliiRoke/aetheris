using Aetheris.Fleet.Configuration;

namespace Aetheris.Fleet.Services;

/// <summary>
/// The price and the time of a repair (task 00066). The numbers are pure functions of what the ship lost and of the
/// settings, so the formulas are tested without a database and the shipyard only reads them.
/// </summary>
/// <remarks>
/// A repair costs the share of the cost of the assembly that is the base plus the weights of what was lost, and takes
/// the share of the assembly time that is the time base plus the weight of what was lost.
/// </remarks>
public static class RepairCostCalculator
{
    /// <summary>
    /// The share of the hull and the armor a ship lost: one minus what is left of the sum of the two.
    /// </summary>
    /// <param name="hull">The hull left.</param>
    /// <param name="hullMax">The hull of a whole ship.</param>
    /// <param name="armor">The armor left.</param>
    /// <param name="armorMax">The armor of a whole ship.</param>
    /// <returns>The share lost, from zero to one.</returns>
    public static decimal LostDefenseShare(double hull, double hullMax, double armor, double armorMax)
    {
        double whole = Math.Max(0, hullMax) + Math.Max(0, armorMax);

        if (whole <= 0)
        {
            return 0m;
        }

        double left = Math.Clamp(hull, 0, Math.Max(0, hullMax)) + Math.Clamp(armor, 0, Math.Max(0, armorMax));

        return (decimal)Math.Clamp(1 - (left / whole), 0, 1);
    }

    /// <summary>
    /// The share of the mass of the parts that are replaced.
    /// </summary>
    /// <param name="replacedMass">The mass of the parts that a repair replaces.</param>
    /// <param name="totalMass">The mass of all the parts of the ship, the hull not counted.</param>
    /// <returns>The share replaced, from zero to one.</returns>
    public static decimal LostModuleShare(decimal replacedMass, decimal totalMass) =>
        totalMass <= 0m ? 0m : Math.Clamp(replacedMass / totalMass, 0m, 1m);

    /// <summary>
    /// What the ship lost in all: a loss of the defense and a loss of the parts together.
    /// </summary>
    /// <param name="lostDefense">The share of the hull and the armor lost.</param>
    /// <param name="lostModules">The share of the parts replaced.</param>
    /// <returns>The share lost, from zero to one.</returns>
    public static decimal LostShare(decimal lostDefense, decimal lostModules) =>
        1m - ((1m - lostDefense) * (1m - lostModules));

    /// <summary>
    /// The share of the cost of the assembly a repair costs.
    /// </summary>
    /// <param name="settings">The settings of the fleet.</param>
    /// <param name="lostDefense">The share of the hull and the armor lost.</param>
    /// <param name="lostModules">The share of the parts replaced.</param>
    /// <returns>The share of the cost.</returns>
    public static decimal CostFactor(FleetSettings settings, decimal lostDefense, decimal lostModules)
    {
        ArgumentNullException.ThrowIfNull(settings);

        return settings.RepairBase + (settings.RepairHullWeight * lostDefense) + (settings.RepairModuleWeight * lostModules);
    }

    /// <summary>
    /// The time of a repair without the technology, in game seconds: the share of the assembly time that is the time
    /// base plus the weight of what was lost, rounded up and never below one second.
    /// </summary>
    /// <param name="settings">The settings of the fleet.</param>
    /// <param name="assemblySeconds">The assembly time of the hull.</param>
    /// <param name="lostShare">The share lost in all.</param>
    /// <returns>The time of the repair.</returns>
    public static long Seconds(FleetSettings settings, long assemblySeconds, decimal lostShare)
    {
        ArgumentNullException.ThrowIfNull(settings);

        decimal factor = settings.RepairTimeBase + (settings.RepairTimeWeight * lostShare);
        long seconds = (long)decimal.Ceiling(Math.Max(0, assemblySeconds) * Math.Max(0m, factor));

        return seconds < 1 ? 1 : seconds;
    }
}
