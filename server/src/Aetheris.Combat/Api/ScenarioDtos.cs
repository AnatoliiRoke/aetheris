using System.Text.Json.Serialization;
using Aetheris.Combat.Services;

namespace Aetheris.Combat.Api;

/// <summary>
/// A rule of a scenario as the player reads and writes it (task 00067).
/// </summary>
/// <param name="Position">The place of the rule, from one.</param>
/// <param name="ConditionCode">The neutral code of the condition.</param>
/// <param name="Operator">One of the operators.</param>
/// <param name="Value">The number the condition is compared with.</param>
/// <param name="ActionCode">The neutral code of the action.</param>
/// <param name="ActionParams">The parameters of the action.</param>
public sealed record ScenarioRuleDto(
    [property: JsonPropertyName("position")] int Position,
    [property: JsonPropertyName("condition_code")] string ConditionCode,
    [property: JsonPropertyName("operator")] string Operator,
    [property: JsonPropertyName("value")] double Value,
    [property: JsonPropertyName("action_code")] string ActionCode,
    [property: JsonPropertyName("action_params")] ScenarioActionParams? ActionParams);

/// <summary>
/// The scenario of a fleet (task 00067).
/// </summary>
/// <param name="FleetId">The fleet.</param>
/// <param name="TemplateCode">The template the rules were copied from, or <see langword="null"/>.</param>
/// <param name="Version">The version the player saves against.</param>
/// <param name="RuleMax">How many rules a scenario may have.</param>
/// <param name="Rules">The rules, in order.</param>
public sealed record ScenarioDto(
    [property: JsonPropertyName("fleet_id")] long FleetId,
    [property: JsonPropertyName("template_code")] string? TemplateCode,
    [property: JsonPropertyName("version")] int Version,
    [property: JsonPropertyName("rule_max")] int RuleMax,
    [property: JsonPropertyName("rules")] IReadOnlyList<ScenarioRuleDto> Rules);

/// <summary>
/// The outcome of a check of a scenario against a test opponent (task 00067).
/// </summary>
/// <param name="Outcome">The result for the fleet: <c>victory</c>, <c>defeat</c> or <c>draw</c>.</param>
/// <param name="MyLossesPercent">The own ships lost, in per cent.</param>
/// <param name="Cycles">How many cycles the battle lasted.</param>
public sealed record ScenarioCheckDto(
    [property: JsonPropertyName("outcome")] string Outcome,
    [property: JsonPropertyName("my_losses_pct")] double MyLossesPercent,
    [property: JsonPropertyName("cycles")] int Cycles);
