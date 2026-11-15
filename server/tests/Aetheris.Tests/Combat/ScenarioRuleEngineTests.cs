using Aetheris.Combat.Services;

namespace Aetheris.Tests.Combat;

/// <summary>
/// The rules of a scenario (task 00067): what each condition looks at, which rule fires first, and which phase a rule acts in.
/// </summary>
public sealed class ScenarioRuleEngineTests
{
    private const long FirstSquadron = 11;
    private const long SecondSquadron = 12;
    private const long ForeignSquadron = 99;
    private const double Ratio = 0.5;
    private const double LossPercent = 40;
    private const double ShieldPercent = 30;
    private const int CycleLimit = 3;
    private const long FormationId = 7;

    private static readonly IReadOnlyCollection<long> FleetSquadrons = [FirstSquadron, SecondSquadron];

    private static readonly ScenarioContext Context = new(
        0.4,
        50,
        4,
        true,
        false,
        new Dictionary<long, double> { [FirstSquadron] = 20, [SecondSquadron] = 80 });

    /// <summary>The force ratio, the losses and the cycle are compared with the operator of the rule.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public void The_numeric_conditions_are_compared_with_the_operator()
    {
        Assert.Single(Evaluate(Rule(ScenarioConditionLogics.ForceRatio, ScenarioOperators.Less, Ratio, ScenarioActionLogics.RetreatFleet)));
        Assert.Empty(Evaluate(Rule(ScenarioConditionLogics.ForceRatio, ScenarioOperators.Greater, Ratio, ScenarioActionLogics.RetreatFleet)));
        Assert.Single(Evaluate(Rule(ScenarioConditionLogics.OwnLossPercent, ScenarioOperators.GreaterOrEqual, LossPercent, ScenarioActionLogics.RetreatFleet)));
        Assert.Empty(Evaluate(Rule(ScenarioConditionLogics.OwnLossPercent, ScenarioOperators.LessOrEqual, LossPercent, ScenarioActionLogics.RetreatFleet)));
        Assert.Single(Evaluate(Rule(ScenarioConditionLogics.CycleNumber, ScenarioOperators.Greater, CycleLimit, ScenarioActionLogics.RetreatFleet)));
        Assert.Empty(Evaluate(Rule(ScenarioConditionLogics.CycleNumber, ScenarioOperators.Equal, CycleLimit, ScenarioActionLogics.RetreatFleet)));
    }

    /// <summary>The carriers and the drones that are seen count as one when seen and as zero when not.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public void The_seen_carriers_and_drones_count_as_one_or_zero()
    {
        Assert.Single(Evaluate(Rule(ScenarioConditionLogics.CarriersVisible, ScenarioOperators.Equal, 1, ScenarioActionLogics.RetreatFleet)));
        Assert.Empty(Evaluate(Rule(ScenarioConditionLogics.DronesVisible, ScenarioOperators.Equal, 1, ScenarioActionLogics.RetreatFleet)));
        Assert.Single(Evaluate(Rule(ScenarioConditionLogics.DronesVisible, ScenarioOperators.Equal, 0, ScenarioActionLogics.RetreatFleet)));
    }

    /// <summary>A condition about squadrons hands the squadrons that meet it to an action that names none.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public void A_squadron_condition_hands_the_matched_squadrons_to_the_action()
    {
        ScenarioAction action = Assert.Single(Evaluate(Rule(ScenarioConditionLogics.SquadronShieldPercent, ScenarioOperators.Less, ShieldPercent, ScenarioActionLogics.RetreatSquadron)));

        Assert.Equal([FirstSquadron], action.SquadronIds);
    }

    /// <summary>A squadron the rule names acts alone, and a squadron of another fleet is never acted on.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public void A_named_squadron_acts_alone_and_a_foreign_one_is_ignored()
    {
        ScenarioAction named = Assert.Single(Evaluate(Rule(
            ScenarioConditionLogics.CycleNumber,
            ScenarioOperators.GreaterOrEqual,
            0,
            ScenarioActionLogics.SetBehavior,
            new ScenarioActionParams(SquadronId: SecondSquadron, BehaviorCode: "behavior_1"))));
        ScenarioAction foreign = Assert.Single(Evaluate(Rule(
            ScenarioConditionLogics.CycleNumber,
            ScenarioOperators.GreaterOrEqual,
            0,
            ScenarioActionLogics.SetBehavior,
            new ScenarioActionParams(SquadronId: ForeignSquadron, BehaviorCode: "behavior_1"))));

        Assert.Equal([SecondSquadron], named.SquadronIds);
        Assert.Equal("behavior_1", named.BehaviorCode);
        Assert.Empty(foreign.SquadronIds);
    }

    /// <summary>The retreat of the fleet takes every squadron of the fleet.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public void The_retreat_of_the_fleet_takes_every_squadron()
    {
        ScenarioAction action = Assert.Single(Evaluate(Rule(ScenarioConditionLogics.CycleNumber, ScenarioOperators.GreaterOrEqual, 0, ScenarioActionLogics.RetreatFleet)));

        Assert.Equal([FirstSquadron, SecondSquadron], action.SquadronIds);
    }

    /// <summary>The first rule that holds acts, and the rules after it are not looked at.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public void The_first_rule_that_holds_acts_alone()
    {
        IReadOnlyList<ScenarioRule> rules =
        [
            new ScenarioRule(2, ScenarioConditionLogics.CycleNumber, ScenarioOperators.GreaterOrEqual, 0, ScenarioActionLogics.RecallDrones, new ScenarioActionParams()),
            new ScenarioRule(1, ScenarioConditionLogics.ForceRatio, ScenarioOperators.Greater, 1, ScenarioActionLogics.RetreatFleet, new ScenarioActionParams()),
            new ScenarioRule(3, ScenarioConditionLogics.CycleNumber, ScenarioOperators.GreaterOrEqual, 0, ScenarioActionLogics.RetreatFleet, new ScenarioActionParams()),
        ];

        ScenarioAction action = Assert.Single(ScenarioRuleEngine.Evaluate(rules, Context, ScenarioPhase.Orders, FleetSquadrons));

        Assert.Equal(ScenarioActionLogics.RecallDrones, action.Logic);
    }

    /// <summary>A formation is applied only in the deployment, and every other action acts only in the orders.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public void A_formation_is_applied_only_in_the_deployment()
    {
        ScenarioRule formation = Rule(
            ScenarioConditionLogics.CycleNumber,
            ScenarioOperators.GreaterOrEqual,
            0,
            ScenarioActionLogics.ApplyFormation,
            new ScenarioActionParams(FormationId: FormationId));
        ScenarioRule retreat = Rule(ScenarioConditionLogics.CycleNumber, ScenarioOperators.GreaterOrEqual, 0, ScenarioActionLogics.RetreatFleet);

        ScenarioAction applied = Assert.Single(ScenarioRuleEngine.Evaluate([formation, retreat], Context, ScenarioPhase.Deploy, FleetSquadrons));
        ScenarioAction acted = Assert.Single(ScenarioRuleEngine.Evaluate([formation, retreat], Context, ScenarioPhase.Orders, FleetSquadrons));

        Assert.Equal(ScenarioActionLogics.ApplyFormation, applied.Logic);
        Assert.Equal(FormationId, applied.FormationId);
        Assert.Equal(ScenarioActionLogics.RetreatFleet, acted.Logic);
    }

    /// <summary>A condition the engine does not know never holds.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public void An_unknown_condition_never_holds()
    {
        Assert.Empty(Evaluate(Rule("unknown_logic", ScenarioOperators.GreaterOrEqual, 0, ScenarioActionLogics.RetreatFleet)));
    }

    private static IReadOnlyList<ScenarioAction> Evaluate(ScenarioRule rule) =>
        ScenarioRuleEngine.Evaluate([rule], Context, ScenarioPhase.Orders, FleetSquadrons);

    private static ScenarioRule Rule(string condition, string op, double value, string action, ScenarioActionParams? parameters = null) =>
        new(1, condition, op, value, action, parameters ?? new ScenarioActionParams());
}
