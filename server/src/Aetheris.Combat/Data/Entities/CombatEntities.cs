namespace Aetheris.Combat.Data.Entities;

/// <summary>
/// The columns shared by a target rule and a behavior (task 00062).
/// </summary>
public interface ICombatRuleRow
{
    /// <summary>Gets or sets the primary key.</summary>
    int Id { get; set; }

    /// <summary>Gets or sets the neutral code, given by the server.</summary>
    string Code { get; set; }

    /// <summary>Gets or sets the logical code an administrator types. It is required and unique.</summary>
    string LogicCode { get; set; }

    /// <summary>Gets or sets the localisation key of the name.</summary>
    string NameKey { get; set; }

    /// <summary>Gets or sets the localisation key of the description.</summary>
    string DescriptionKey { get; set; }

    /// <summary>Gets or sets the key of the picture, or <see langword="null"/> when the row has none.</summary>
    string? ImageKey { get; set; }

    /// <summary>Gets or sets the order of the row in the lists.</summary>
    int SortOrder { get; set; }

    /// <summary>Gets or sets a value indicating whether the row is archived.</summary>
    bool IsArchived { get; set; }

    /// <summary>Gets or sets the version of the row, raised by every change.</summary>
    int Version { get; set; }
}

/// <summary>
/// A rule that chooses a target (task 00062). The name lives in the texts.
/// </summary>
public sealed class TargetRuleEntity : ICombatRuleRow
{
    /// <inheritdoc />
    public int Id { get; set; }

    /// <inheritdoc />
    public string Code { get; set; } = string.Empty;

    /// <inheritdoc />
    public string LogicCode { get; set; } = string.Empty;

    /// <inheritdoc />
    public string NameKey { get; set; } = string.Empty;

    /// <inheritdoc />
    public string DescriptionKey { get; set; } = string.Empty;

    /// <inheritdoc />
    public string? ImageKey { get; set; }

    /// <inheritdoc />
    public int SortOrder { get; set; }

    /// <inheritdoc />
    public bool IsArchived { get; set; }

    /// <inheritdoc />
    public int Version { get; set; } = 1;
}

/// <summary>
/// A behavior of a formation (task 00062). The name lives in the texts.
/// </summary>
public sealed class BehaviorEntity : ICombatRuleRow
{
    /// <inheritdoc />
    public int Id { get; set; }

    /// <inheritdoc />
    public string Code { get; set; } = string.Empty;

    /// <inheritdoc />
    public string LogicCode { get; set; } = string.Empty;

    /// <inheritdoc />
    public string NameKey { get; set; } = string.Empty;

    /// <inheritdoc />
    public string DescriptionKey { get; set; } = string.Empty;

    /// <inheritdoc />
    public string? ImageKey { get; set; }

    /// <inheritdoc />
    public int SortOrder { get; set; }

    /// <inheritdoc />
    public bool IsArchived { get; set; }

    /// <inheritdoc />
    public int Version { get; set; } = 1;
}

/// <summary>
/// The columns of a reference row that the scenarios of a fleet are made of (task 00067): the shape of a target rule
/// and of a behavior, shared by the conditions, the actions and the templates.
/// </summary>
public abstract class ScenarioRuleRow : ICombatRuleRow
{
    /// <inheritdoc />
    public int Id { get; set; }

    /// <inheritdoc />
    public string Code { get; set; } = string.Empty;

    /// <inheritdoc />
    public string LogicCode { get; set; } = string.Empty;

    /// <inheritdoc />
    public string NameKey { get; set; } = string.Empty;

    /// <inheritdoc />
    public string DescriptionKey { get; set; } = string.Empty;

    /// <inheritdoc />
    public string? ImageKey { get; set; }

    /// <inheritdoc />
    public int SortOrder { get; set; }

    /// <inheritdoc />
    public bool IsArchived { get; set; }

    /// <inheritdoc />
    public int Version { get; set; } = 1;
}

/// <summary>A condition of a rule of a scenario: what the rule looks at (task 00067). The name lives in the texts.</summary>
public sealed class ScenarioConditionEntity : ScenarioRuleRow
{
}

/// <summary>An action of a rule of a scenario: what the rule does (task 00067). The name lives in the texts.</summary>
public sealed class ScenarioActionEntity : ScenarioRuleRow
{
}

/// <summary>A ready scenario a fleet may start from (task 00067). The name lives in the texts; the rules are rows of their own.</summary>
public sealed class ScenarioTemplateEntity : ScenarioRuleRow
{
    /// <summary>Gets or sets a value indicating whether a new fleet starts with this template. One template is the default.</summary>
    public bool IsDefault { get; set; }
}

/// <summary>
/// A rule of a template (task 00067): the same fields as a rule of a fleet, so applying a template copies the rows.
/// </summary>
public sealed class ScenarioTemplateRuleEntity
{
    /// <summary>Gets or sets the primary key.</summary>
    public long Id { get; set; }

    /// <summary>Gets or sets the template.</summary>
    public int TemplateId { get; set; }

    /// <summary>Gets or sets the place of the rule in the template, from one.</summary>
    public short Position { get; set; }

    /// <summary>Gets or sets the neutral code of the condition.</summary>
    public string ConditionCode { get; set; } = string.Empty;

    /// <summary>Gets or sets the operator, one of <see cref="Aetheris.Combat.Services.ScenarioOperators"/>.</summary>
    public string Operator { get; set; } = string.Empty;

    /// <summary>Gets or sets the number the condition is compared with.</summary>
    public double Value { get; set; }

    /// <summary>Gets or sets the neutral code of the action.</summary>
    public string ActionCode { get; set; } = string.Empty;

    /// <summary>Gets or sets the parameters of the action as a document.</summary>
    public string ActionParamsJson { get; set; } = "{}";
}

/// <summary>
/// The scenario of a fleet (task 00067): the template it started from and the version the player saves against.
/// The rules are rows of their own.
/// </summary>
public sealed class CombatScenarioEntity
{
    /// <summary>Gets or sets the fleet: the key of the scenario.</summary>
    public long FleetId { get; set; }

    /// <summary>Gets or sets the neutral code of the template the rules were copied from, or <see langword="null"/> for rules the player wrote.</summary>
    public string? TemplateCode { get; set; }

    /// <summary>Gets or sets the moment the scenario was changed.</summary>
    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>Gets or sets the version, raised by every save.</summary>
    public int Version { get; set; } = 1;

    /// <summary>Gets or sets the moment of the last check of the scenario, or <see langword="null"/>.</summary>
    public DateTimeOffset? LastCheckAt { get; set; }
}

/// <summary>
/// A rule of the scenario of a fleet (task 00067): if the condition holds, the action is done.
/// </summary>
public sealed class CombatScenarioRuleEntity
{
    /// <summary>Gets or sets the primary key.</summary>
    public long Id { get; set; }

    /// <summary>Gets or sets the fleet.</summary>
    public long FleetId { get; set; }

    /// <summary>Gets or sets the place of the rule, from one. The rules are checked in this order.</summary>
    public short Position { get; set; }

    /// <summary>Gets or sets the neutral code of the condition.</summary>
    public string ConditionCode { get; set; } = string.Empty;

    /// <summary>Gets or sets the operator, one of <see cref="Aetheris.Combat.Services.ScenarioOperators"/>.</summary>
    public string Operator { get; set; } = string.Empty;

    /// <summary>Gets or sets the number the condition is compared with.</summary>
    public double Value { get; set; }

    /// <summary>Gets or sets the neutral code of the action.</summary>
    public string ActionCode { get; set; } = string.Empty;

    /// <summary>Gets or sets the parameters of the action as a document.</summary>
    public string ActionParamsJson { get; set; } = "{}";
}
