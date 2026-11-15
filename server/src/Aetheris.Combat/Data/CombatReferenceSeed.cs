using System.Text.Json;
using Aetheris.Combat.Api;
using Aetheris.Core.Data;

namespace Aetheris.Combat.Data;

/// <summary>
/// The starting rows of the target rules and the behaviors (task 00062).
/// </summary>
public static class CombatReferenceSeed
{
    /// <summary>The name of the embedded starting data.</summary>
    public const string ResourceName = "Aetheris.Combat.combat-reference-seed.json";

    /// <summary>The author of the texts of the starting data.</summary>
    public const string SeedAuthor = "combat_seed";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };

    /// <summary>
    /// Reads and checks the starting data.
    /// </summary>
    /// <returns>The starting data.</returns>
    /// <exception cref="InvalidOperationException">A code is missing, malformed or repeated.</exception>
    public static CombatSeedFile Load()
    {
        using Stream stream = typeof(CombatReferenceSeed).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"The embedded starting data {ResourceName} is missing.");

        CombatSeedFile seed = JsonSerializer.Deserialize<CombatSeedFile>(stream, JsonOptions)
            ?? throw new InvalidOperationException($"The embedded starting data {ResourceName} is empty.");

        Validate(seed);

        return seed;
    }

    /// <summary>
    /// Checks the codes and the logical codes of the file.
    /// </summary>
    /// <param name="seed">The starting data.</param>
    /// <exception cref="InvalidOperationException">A code is missing, malformed or repeated.</exception>
    public static void Validate(CombatSeedFile seed)
    {
        ArgumentNullException.ThrowIfNull(seed);

        SeedCodeRules.Validate(seed.TargetRules.Select(row => row.Code), "target rule");
        SeedCodeRules.Validate(seed.Behaviors.Select(row => row.Code), "behavior");
        CheckLogic(seed.TargetRules, "target rule");
        CheckLogic(seed.Behaviors, "behavior");

        SeedCodeRules.Validate(seed.ScenarioConditions.Select(row => row.Code), "scenario condition");
        SeedCodeRules.Validate(seed.ScenarioActions.Select(row => row.Code), "scenario action");
        SeedCodeRules.Validate(seed.ScenarioTemplates.Select(row => row.Code), "scenario template");
        CheckLogic([.. seed.ScenarioTemplates.Select(row => new CombatSeedRule(row.Code, row.LogicCode, row.SortOrder, row.Name, row.Description))], "scenario template");
        CheckLogic(seed.ScenarioConditions, "scenario condition");
        CheckLogic(seed.ScenarioActions, "scenario action");

        if (seed.ScenarioTemplates.Count(row => row.IsDefault) != 1)
        {
            throw new InvalidOperationException("The starting data names exactly one default scenario template.");
        }

        HashSet<string> conditions = [.. seed.ScenarioConditions.Select(row => row.Code)];
        HashSet<string> actions = [.. seed.ScenarioActions.Select(row => row.Code)];

        foreach (CombatSeedTemplateRule rule in seed.ScenarioTemplates.SelectMany(template => template.Rules))
        {
            if (!conditions.Contains(rule.Condition) || !actions.Contains(rule.Action) || !Services.ScenarioOperators.All.Contains(rule.Operator))
            {
                throw new InvalidOperationException($"A rule of a scenario template names an unknown condition, action or operator ({rule.Condition}, {rule.Operator}, {rule.Action}).");
            }
        }
    }

    private static void CheckLogic(IReadOnlyList<CombatSeedRule> rows, string kind)
    {
        HashSet<string> seen = new(StringComparer.Ordinal);

        foreach (CombatSeedRule row in rows)
        {
            if (string.IsNullOrWhiteSpace(row.LogicCode) || !CombatLogicCodes.Accepts(row.LogicCode) || row.LogicCode.Length > CombatLogicCodes.MaxLength)
            {
                throw new InvalidOperationException($"The logical code '{row.LogicCode}' of a {kind} is not acceptable.");
            }

            if (!seen.Add(row.LogicCode))
            {
                throw new InvalidOperationException($"The starting data gives the {kind} logical code '{row.LogicCode}' twice.");
            }
        }
    }
}

/// <summary>The starting data of the combat module.</summary>
/// <param name="TargetRules">The target rules.</param>
/// <param name="Behaviors">The behaviors.</param>
/// <param name="ScenarioConditions">The conditions of the rules of the scenarios (task 00067).</param>
/// <param name="ScenarioActions">The actions of the rules of the scenarios (task 00067).</param>
/// <param name="ScenarioTemplates">The templates of the scenarios (task 00067).</param>
public sealed record CombatSeedFile(
    IReadOnlyList<CombatSeedRule> TargetRules,
    IReadOnlyList<CombatSeedRule> Behaviors,
    IReadOnlyList<CombatSeedRule> ScenarioConditions,
    IReadOnlyList<CombatSeedRule> ScenarioActions,
    IReadOnlyList<CombatSeedTemplate> ScenarioTemplates);

/// <summary>One template of the scenarios in the starting data (task 00067).</summary>
/// <param name="Code">The neutral code.</param>
/// <param name="LogicCode">The logical code: a stable name of the template.</param>
/// <param name="SortOrder">The order in the lists.</param>
/// <param name="IsDefault">Whether a new fleet starts with it.</param>
/// <param name="Name">The name by language.</param>
/// <param name="Description">The description by language.</param>
/// <param name="Rules">The rules of the template, in order.</param>
public sealed record CombatSeedTemplate(
    string Code,
    string LogicCode,
    int SortOrder,
    bool IsDefault,
    IReadOnlyDictionary<string, string> Name,
    IReadOnlyDictionary<string, string> Description,
    IReadOnlyList<CombatSeedTemplateRule> Rules);

/// <summary>One rule of a template in the starting data (task 00067).</summary>
/// <param name="Condition">The neutral code of the condition.</param>
/// <param name="Operator">One of the operators.</param>
/// <param name="Value">The number the condition is compared with.</param>
/// <param name="Action">The neutral code of the action.</param>
/// <param name="Params">The parameters of the action.</param>
public sealed record CombatSeedTemplateRule(
    string Condition,
    string Operator,
    double Value,
    string Action,
    Services.ScenarioActionParams? Params);

/// <summary>One reference row of the starting data.</summary>
/// <param name="Code">The neutral code.</param>
/// <param name="LogicCode">The logical code.</param>
/// <param name="SortOrder">The order in the lists.</param>
/// <param name="Name">The name by language.</param>
/// <param name="Description">The description by language.</param>
public sealed record CombatSeedRule(
    string Code,
    string LogicCode,
    int SortOrder,
    IReadOnlyDictionary<string, string> Name,
    IReadOnlyDictionary<string, string> Description);
