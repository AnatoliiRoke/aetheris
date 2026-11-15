using Aetheris.Combat.Data.Entities;
using Aetheris.Combat.Services;

namespace Aetheris.Tests.Combat;

/// <summary>
/// Who is not there (task 00067): a side that is not ready and gave no order since the phase began.
/// </summary>
public sealed class ScenarioDriverTests
{
    private static readonly DateTimeOffset PhaseStart = new(2026, 11, 15, 12, 0, 0, TimeSpan.Zero);

    /// <summary>A side that never gave an order and is not ready is not there.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public void A_side_without_orders_is_absent()
    {
        Assert.True(ScenarioDriver.IsAbsent(new CombatFleetEntity { Ready = false, LastOrderAt = null }, PhaseStart));
    }

    /// <summary>An order from an earlier phase does not make a side present in this one.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public void An_order_of_an_earlier_phase_does_not_count()
    {
        Assert.True(ScenarioDriver.IsAbsent(new CombatFleetEntity { Ready = false, LastOrderAt = PhaseStart.AddSeconds(-1) }, PhaseStart));
    }

    /// <summary>An order given in the phase, or the word that the side is ready, makes the side present.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public void A_side_that_gave_an_order_or_is_ready_is_present()
    {
        Assert.False(ScenarioDriver.IsAbsent(new CombatFleetEntity { Ready = false, LastOrderAt = PhaseStart }, PhaseStart));
        Assert.False(ScenarioDriver.IsAbsent(new CombatFleetEntity { Ready = false, LastOrderAt = PhaseStart.AddSeconds(5) }, PhaseStart));
        Assert.False(ScenarioDriver.IsAbsent(new CombatFleetEntity { Ready = true, LastOrderAt = null }, PhaseStart));
    }
}
