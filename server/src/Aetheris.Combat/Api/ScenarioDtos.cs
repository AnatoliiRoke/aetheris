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
/// <param name="UpdatedAt">When the scenario was saved last.</param>
/// <param name="CheckAvailableAt">The moment the next check is allowed, or <see langword="null"/> when one may start now.</param>
public sealed record ScenarioDto(
    [property: JsonPropertyName("fleet_id")] long FleetId,
    [property: JsonPropertyName("template_code")] string? TemplateCode,
    [property: JsonPropertyName("version")] int Version,
    [property: JsonPropertyName("rule_max")] int RuleMax,
    [property: JsonPropertyName("rules")] IReadOnlyList<ScenarioRuleDto> Rules,
    [property: JsonPropertyName("updated_at")] DateTimeOffset UpdatedAt,
    [property: JsonPropertyName("check_available_at")] DateTimeOffset? CheckAvailableAt);

/// <summary>
/// The outcome of a check of a scenario against a test opponent (task 00067).
/// </summary>
/// <param name="Outcome">The result for the fleet: <c>victory</c>, <c>defeat</c> or <c>draw</c>.</param>
/// <param name="MyLossesPercent">The own ships lost, in per cent.</param>
/// <param name="Cycles">How many cycles the battle lasted.</param>
/// <param name="OpponentLossesPercent">The ships of the test opponent lost, in per cent.</param>
/// <param name="Fired">The rules that acted, in the order they acted.</param>
public sealed record ScenarioCheckDto(
    [property: JsonPropertyName("outcome")] string Outcome,
    [property: JsonPropertyName("my_losses_pct")] double MyLossesPercent,
    [property: JsonPropertyName("cycles")] int Cycles,
    [property: JsonPropertyName("opponent_losses_pct")] double OpponentLossesPercent,
    [property: JsonPropertyName("fired")] IReadOnlyList<ScenarioFiredDto> Fired);

/// <summary>
/// A rule that acted in a check of a scenario (task 00070).
/// </summary>
/// <param name="Cycle">The cycle the rule acted in, from zero.</param>
/// <param name="Position">The place of the rule in the scenario, from one.</param>
public sealed record ScenarioFiredDto(
    [property: JsonPropertyName("cycle")] int Cycle,
    [property: JsonPropertyName("position")] int Position);

/// <summary>
/// A row of a reference the combat screens show by name (task 00070): a behavior or a rule of the targets.
/// </summary>
/// <param name="Code">The neutral code.</param>
/// <param name="NameKey">The key of the name in the texts of the game data.</param>
/// <param name="DescriptionKey">The key of the description.</param>
/// <param name="LogicCode">The logical code.</param>
public sealed record CombatReferenceRowDto(
    [property: JsonPropertyName("code")] string Code,
    [property: JsonPropertyName("name_key")] string NameKey,
    [property: JsonPropertyName("description_key")] string DescriptionKey,
    [property: JsonPropertyName("logic_code")] string LogicCode);

/// <summary>
/// A condition of a rule of a scenario with what the editor needs to ask for its value.
/// </summary>
/// <param name="Code">The neutral code.</param>
/// <param name="NameKey">The key of the name.</param>
/// <param name="DescriptionKey">The key of the description.</param>
/// <param name="Unit">The unit the value is shown in.</param>
/// <param name="Min">The least value.</param>
/// <param name="Max">The greatest value.</param>
/// <param name="AboutSquadron">Whether the condition looks at squadrons, so an action on a squadron may take the squadrons that meet it.</param>
public sealed record ScenarioConditionDto(
    [property: JsonPropertyName("code")] string Code,
    [property: JsonPropertyName("name_key")] string NameKey,
    [property: JsonPropertyName("description_key")] string DescriptionKey,
    [property: JsonPropertyName("unit")] string Unit,
    [property: JsonPropertyName("min")] double Min,
    [property: JsonPropertyName("max")] double Max,
    [property: JsonPropertyName("about_squadron")] bool AboutSquadron);

/// <summary>
/// An action of a rule of a scenario with what the editor needs to ask for its parameters.
/// </summary>
/// <param name="Code">The neutral code.</param>
/// <param name="NameKey">The key of the name.</param>
/// <param name="DescriptionKey">The key of the description.</param>
/// <param name="Parameters">What the action needs: <c>formation</c>, <c>squadron</c>, <c>behavior</c> or <c>target_rule</c>.</param>
/// <param name="Phase">The phase the action acts in: <c>deploy</c> or <c>orders</c>.</param>
public sealed record ScenarioActionDto(
    [property: JsonPropertyName("code")] string Code,
    [property: JsonPropertyName("name_key")] string NameKey,
    [property: JsonPropertyName("description_key")] string DescriptionKey,
    [property: JsonPropertyName("parameters")] IReadOnlyList<string> Parameters,
    [property: JsonPropertyName("phase")] string Phase);

/// <summary>
/// A ready scenario a fleet may start from.
/// </summary>
/// <param name="Code">The neutral code.</param>
/// <param name="NameKey">The key of the name.</param>
/// <param name="DescriptionKey">The key of the description.</param>
/// <param name="IsDefault">Whether a new fleet starts with it.</param>
public sealed record ScenarioTemplateDto(
    [property: JsonPropertyName("code")] string Code,
    [property: JsonPropertyName("name_key")] string NameKey,
    [property: JsonPropertyName("description_key")] string DescriptionKey,
    [property: JsonPropertyName("is_default")] bool IsDefault);

/// <summary>
/// The references of the combat screens: the behaviors and the target rules the orders name, and the conditions, the actions and the templates of the scenarios (task 00070).
/// </summary>
/// <param name="Behaviors">The behaviors.</param>
/// <param name="TargetRules">The rules of the targets.</param>
/// <param name="ScenarioConditions">The conditions.</param>
/// <param name="ScenarioActions">The actions.</param>
/// <param name="ScenarioTemplates">The templates.</param>
public sealed record CombatReferencesDto(
    [property: JsonPropertyName("behaviors")] IReadOnlyList<CombatReferenceRowDto> Behaviors,
    [property: JsonPropertyName("target_rules")] IReadOnlyList<CombatReferenceRowDto> TargetRules,
    [property: JsonPropertyName("scenario_conditions")] IReadOnlyList<ScenarioConditionDto> ScenarioConditions,
    [property: JsonPropertyName("scenario_actions")] IReadOnlyList<ScenarioActionDto> ScenarioActions,
    [property: JsonPropertyName("scenario_templates")] IReadOnlyList<ScenarioTemplateDto> ScenarioTemplates);
