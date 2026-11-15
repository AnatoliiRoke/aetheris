using System.Text.Json.Serialization;
using Aetheris.Combat.Data.Entities;

namespace Aetheris.Combat.Services;

/// <summary>
/// The operators of a rule of a scenario (task 00067). They are logical codes of the code, not a free text: the
/// column holds only these five.
/// </summary>
public static class ScenarioOperators
{
    /// <summary>Less than.</summary>
    public const string Less = "<";

    /// <summary>Less than or equal.</summary>
    public const string LessOrEqual = "<=";

    /// <summary>More than.</summary>
    public const string Greater = ">";

    /// <summary>More than or equal.</summary>
    public const string GreaterOrEqual = ">=";

    /// <summary>Equal.</summary>
    public const string Equal = "=";

    /// <summary>Gets every operator.</summary>
    public static IReadOnlyList<string> All { get; } = [Less, LessOrEqual, Greater, GreaterOrEqual, Equal];

    /// <summary>
    /// Compares two numbers.
    /// </summary>
    /// <param name="logic">One of the operators.</param>
    /// <param name="left">What the condition measures.</param>
    /// <param name="right">What the rule compares it with.</param>
    /// <returns>Whether the comparison holds; <see langword="false"/> for an unknown operator.</returns>
    public static bool Holds(string logic, double left, double right) => logic switch
    {
        Less => left < right,
        LessOrEqual => left <= right,
        Greater => left > right,
        GreaterOrEqual => left >= right,
        Equal => Math.Abs(left - right) < double.Epsilon,
        _ => false,
    };
}

/// <summary>
/// The logical codes of the conditions of a rule (task 00067). A row of the reference names one of them; a condition
/// the code does not know cannot be evaluated and is refused when the scenario is saved.
/// </summary>
public static class ScenarioConditionLogics
{
    /// <summary>The own force over the force of the enemy that is seen.</summary>
    public const string ForceRatio = "force_ratio";

    /// <summary>The own losses in per cent of the ships of the side.</summary>
    public const string OwnLossPercent = "own_loss_pct";

    /// <summary>The number of the cycle.</summary>
    public const string CycleNumber = "cycle_number";

    /// <summary>One when a carrier of the enemy is seen, zero when not.</summary>
    public const string CarriersVisible = "carriers_visible";

    /// <summary>One when a drone of the enemy is seen, zero when not.</summary>
    public const string DronesVisible = "drones_visible";

    /// <summary>The shield of a squadron of the fleet, in per cent of its capacity.</summary>
    public const string SquadronShieldPercent = "squadron_shield_pct";

    /// <summary>Gets every logical code a condition may have.</summary>
    public static IReadOnlyList<string> All { get; } =
        [ForceRatio, OwnLossPercent, CycleNumber, CarriersVisible, DronesVisible, SquadronShieldPercent];

    /// <summary>
    /// Tells whether the condition is about a squadron: the squadrons that meet it are the squadrons an action without a named squadron acts on.
    /// </summary>
    /// <param name="logic">The logical code of the condition.</param>
    /// <returns><see langword="true"/> for a condition about a squadron.</returns>
    public static bool AboutSquadron(string logic) => logic == SquadronShieldPercent;
}

/// <summary>
/// What a player may type for a condition of a scenario: the unit the value is shown in and the bounds the server accepts (task 00070).
/// </summary>
/// <param name="Unit">The unit of the value: the client has a text for each.</param>
/// <param name="Min">The least value.</param>
/// <param name="Max">The greatest value.</param>
public sealed record ScenarioValueRange(string Unit, double Min, double Max);

/// <summary>
/// The units and the bounds of the values of the conditions; the save of a scenario and the references of the client read the same table.
/// </summary>
public static class ScenarioValueRanges
{
    /// <summary>The unit of a ratio of forces.</summary>
    public const string RatioUnit = "ratio";

    /// <summary>The unit of a share in per cent.</summary>
    public const string PercentUnit = "percent";

    /// <summary>The unit of a number of a cycle.</summary>
    public const string CycleUnit = "cycle";

    /// <summary>The unit of a yes or no, one or zero.</summary>
    public const string FlagUnit = "flag";

    private const double FullPercent = 100d;
    private const double FlagMaximum = 1d;
    private const double RatioMaximum = 1_000_000d;

    /// <summary>
    /// Gives the unit and the bounds of the value of a condition.
    /// </summary>
    /// <param name="conditionLogic">The logical code of the condition.</param>
    /// <param name="maxCycles">The number of cycles a battle may last.</param>
    /// <returns>The range, or <see langword="null"/> for a condition the engine does not know.</returns>
    public static ScenarioValueRange? Of(string conditionLogic, int maxCycles) => conditionLogic switch
    {
        ScenarioConditionLogics.OwnLossPercent or ScenarioConditionLogics.SquadronShieldPercent => new ScenarioValueRange(PercentUnit, 0, FullPercent),
        ScenarioConditionLogics.CarriersVisible or ScenarioConditionLogics.DronesVisible => new ScenarioValueRange(FlagUnit, 0, FlagMaximum),
        ScenarioConditionLogics.CycleNumber => new ScenarioValueRange(CycleUnit, 0, maxCycles),
        ScenarioConditionLogics.ForceRatio => new ScenarioValueRange(RatioUnit, 0, RatioMaximum),
        _ => null,
    };
}

/// <summary>
/// The logical codes of the actions of a rule (task 00067).
/// </summary>
public static class ScenarioActionLogics
{
    /// <summary>Applies a formation of the fleet; it works in the deployment only.</summary>
    public const string ApplyFormation = "apply_formation";

    /// <summary>Every squadron of the fleet retreats.</summary>
    public const string RetreatFleet = "retreat_fleet";

    /// <summary>A squadron retreats.</summary>
    public const string RetreatSquadron = "retreat_squadron";

    /// <summary>A squadron takes a behavior.</summary>
    public const string SetBehavior = "set_behavior";

    /// <summary>A squadron takes a rule of the targets.</summary>
    public const string SetTargetRule = "set_target_rule";

    /// <summary>A squadron launches its drones.</summary>
    public const string LaunchDrones = "launch_drones";

    /// <summary>A squadron recalls its drones.</summary>
    public const string RecallDrones = "recall_drones";

    /// <summary>Gets every logical code an action may have.</summary>
    public static IReadOnlyList<string> All { get; } =
        [ApplyFormation, RetreatFleet, RetreatSquadron, SetBehavior, SetTargetRule, LaunchDrones, RecallDrones];

    /// <summary>
    /// Tells whether the action acts on a squadron.
    /// </summary>
    /// <param name="logic">The logical code of the action.</param>
    /// <returns><see langword="true"/> for an action on a squadron.</returns>
    public static bool OnSquadron(string logic) =>
        logic is RetreatSquadron or SetBehavior or SetTargetRule or LaunchDrones or RecallDrones;

    /// <summary>The parameter that names a formation.</summary>
    public const string FormationParameter = "formation";

    /// <summary>The parameter that names a squadron of the formation.</summary>
    public const string SquadronParameter = "squadron";

    /// <summary>The parameter that names a behavior.</summary>
    public const string BehaviorParameter = "behavior";

    /// <summary>The parameter that names a rule of the targets.</summary>
    public const string TargetRuleParameter = "target_rule";

    /// <summary>
    /// Tells what an action needs the player to name, so the editor of a scenario asks for exactly that.
    /// </summary>
    /// <param name="logic">The logical code of the action.</param>
    /// <returns>The parameters, in the order the editor shows them.</returns>
    public static IReadOnlyList<string> ParametersOf(string logic) => logic switch
    {
        ApplyFormation => [FormationParameter],
        SetBehavior => [SquadronParameter, BehaviorParameter],
        SetTargetRule => [SquadronParameter, TargetRuleParameter],
        RetreatSquadron or LaunchDrones or RecallDrones => [SquadronParameter],
        _ => [],
    };

    /// <summary>
    /// Tells the phase an action acts in: a formation in the deployment and every other action in the orders.
    /// </summary>
    /// <param name="logic">The logical code of the action.</param>
    /// <returns>The phase of the battle.</returns>
    public static string PhaseOf(string logic) => logic == ApplyFormation ? BattlePhases.Deploy : BattlePhases.Orders;
}

/// <summary>
/// The parameters of an action as they are kept in the rule (task 00067).
/// </summary>
/// <param name="FormationId">The formation to apply, for <c>apply_formation</c>.</param>
/// <param name="SquadronId">The squadron to act on, or nothing when the action acts on the squadrons that met the condition.</param>
/// <param name="BehaviorCode">The neutral code of the behavior, for <c>set_behavior</c>.</param>
/// <param name="TargetRuleCode">The neutral code of the rule of the targets, for <c>set_target_rule</c>.</param>
public sealed record ScenarioActionParams(
    [property: JsonPropertyName("formation_id")] long? FormationId = null,
    [property: JsonPropertyName("squadron_id")] long? SquadronId = null,
    [property: JsonPropertyName("behavior_code")] string? BehaviorCode = null,
    [property: JsonPropertyName("target_rule_code")] string? TargetRuleCode = null);

/// <summary>
/// A rule of a scenario with the logical codes of its condition and its action (task 00067).
/// </summary>
/// <param name="Position">The place of the rule, from one.</param>
/// <param name="ConditionLogic">The logical code of the condition.</param>
/// <param name="Operator">One of <see cref="ScenarioOperators"/>.</param>
/// <param name="Value">The number the condition is compared with.</param>
/// <param name="ActionLogic">The logical code of the action.</param>
/// <param name="Params">The parameters of the action.</param>
public sealed record ScenarioRule(
    int Position,
    string ConditionLogic,
    string Operator,
    double Value,
    string ActionLogic,
    ScenarioActionParams Params);

/// <summary>
/// What the rules of a scenario look at: the numbers of one side at the start of a phase (task 00067).
/// </summary>
/// <param name="ForceRatio">The own force over the force of the enemy that is seen; infinite when no enemy is seen.</param>
/// <param name="OwnLossPercent">The own losses, in per cent.</param>
/// <param name="CycleNumber">The number of the cycle.</param>
/// <param name="CarriersVisible">Whether a carrier of the enemy is seen.</param>
/// <param name="DronesVisible">Whether a drone of the enemy is seen.</param>
/// <param name="SquadronShieldPercent">The shield of every squadron of the fleet that has one, in per cent, by the squadron.</param>
public sealed record ScenarioContext(
    double ForceRatio,
    double OwnLossPercent,
    int CycleNumber,
    bool CarriersVisible,
    bool DronesVisible,
    IReadOnlyDictionary<long, double> SquadronShieldPercent);

/// <summary>
/// What a rule that fired asks for (task 00067).
/// </summary>
/// <param name="Logic">The logical code of the action.</param>
/// <param name="SquadronIds">The squadrons the action acts on; empty for an action on the whole fleet or on a formation.</param>
/// <param name="FormationId">The formation to apply.</param>
/// <param name="BehaviorCode">The neutral code of the behavior to take.</param>
/// <param name="TargetRuleCode">The neutral code of the rule of the targets to take.</param>
/// <param name="Position">The place of the rule that gave the action, from one.</param>
public sealed record ScenarioAction(
    string Logic,
    IReadOnlyList<long> SquadronIds,
    long? FormationId,
    string? BehaviorCode,
    string? TargetRuleCode,
    int Position = 0);

/// <summary>
/// The phases a scenario acts in (task 00067).
/// </summary>
public enum ScenarioPhase
{
    /// <summary>The deployment: only the rules that apply a formation count.</summary>
    Deploy,

    /// <summary>The orders: every rule counts but the ones that apply a formation.</summary>
    Orders,
}

/// <summary>
/// Evaluates the rules of a scenario (task 00067): the rules are looked at in turn and the first one that holds acts.
/// The function reads no thresholds of its own: the number of a rule is its own.
/// </summary>
public static class ScenarioRuleEngine
{
    /// <summary>
    /// Finds what the first rule that holds asks for.
    /// </summary>
    /// <param name="rules">The rules of the scenario.</param>
    /// <param name="context">What the rules look at.</param>
    /// <param name="phase">The phase the scenario acts in.</param>
    /// <param name="fleetSquadronIds">The squadrons of the fleet, for a rule that acts on every squadron.</param>
    /// <returns>The action of the first rule that holds, or an empty list when none does.</returns>
    public static IReadOnlyList<ScenarioAction> Evaluate(
        IReadOnlyList<ScenarioRule> rules,
        ScenarioContext context,
        ScenarioPhase phase,
        IReadOnlyCollection<long> fleetSquadronIds)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(fleetSquadronIds);

        foreach (ScenarioRule rule in rules.OrderBy(entry => entry.Position))
        {
            bool formation = rule.ActionLogic == ScenarioActionLogics.ApplyFormation;

            if (formation != (phase == ScenarioPhase.Deploy))
            {
                continue;
            }

            (bool holds, IReadOnlyList<long> matched) = Holds(rule, context);

            if (!holds)
            {
                continue;
            }

            return [Action(rule, matched, fleetSquadronIds)];
        }

        return [];
    }

    private static (bool Holds, IReadOnlyList<long> Matched) Holds(ScenarioRule rule, ScenarioContext context)
    {
        switch (rule.ConditionLogic)
        {
            case ScenarioConditionLogics.ForceRatio:
                return (ScenarioOperators.Holds(rule.Operator, context.ForceRatio, rule.Value), []);
            case ScenarioConditionLogics.OwnLossPercent:
                return (ScenarioOperators.Holds(rule.Operator, context.OwnLossPercent, rule.Value), []);
            case ScenarioConditionLogics.CycleNumber:
                return (ScenarioOperators.Holds(rule.Operator, context.CycleNumber, rule.Value), []);
            case ScenarioConditionLogics.CarriersVisible:
                return (ScenarioOperators.Holds(rule.Operator, context.CarriersVisible ? 1 : 0, rule.Value), []);
            case ScenarioConditionLogics.DronesVisible:
                return (ScenarioOperators.Holds(rule.Operator, context.DronesVisible ? 1 : 0, rule.Value), []);
            case ScenarioConditionLogics.SquadronShieldPercent:
                long[] matched =
                [
                    .. context.SquadronShieldPercent
                        .Where(entry => ScenarioOperators.Holds(rule.Operator, entry.Value, rule.Value))
                        .Select(entry => entry.Key)
                        .Order(),
                ];

                return (matched.Length > 0, matched);
            default:
                return (false, []);
        }
    }

    private static ScenarioAction Action(ScenarioRule rule, IReadOnlyList<long> matched, IReadOnlyCollection<long> fleetSquadronIds)
    {
        IReadOnlyList<long> squadrons = rule.ActionLogic switch
        {
            ScenarioActionLogics.RetreatFleet => [.. fleetSquadronIds.Order()],
            _ when ScenarioActionLogics.OnSquadron(rule.ActionLogic) =>
                rule.Params.SquadronId is long named
                    ? fleetSquadronIds.Contains(named) ? [named] : []
                    : matched,
            _ => [],
        };

        return new ScenarioAction(rule.ActionLogic, squadrons, rule.Params.FormationId, rule.Params.BehaviorCode, rule.Params.TargetRuleCode, rule.Position);
    }
}
