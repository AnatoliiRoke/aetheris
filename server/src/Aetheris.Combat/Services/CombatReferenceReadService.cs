using Aetheris.Combat.Api;
using Aetheris.Combat.Data;
using Aetheris.Combat.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Aetheris.Combat.Services;

/// <summary>
/// Reads the references the combat screens show by name (task 00070): the behaviors and the rules of the targets the orders name, and the conditions, the actions and the templates of the scenarios.
/// </summary>
/// <remarks>
/// A row that is archived is not offered. The names are keys of the texts of the game data; the client reads them from the pack of its language.
/// </remarks>
public sealed class CombatReferenceReadService
{
    private readonly CombatDbContext _dbContext;
    private readonly BattleSetupService _setup;

    /// <summary>
    /// Initializes a new instance of the <see cref="CombatReferenceReadService"/> class.
    /// </summary>
    /// <param name="dbContext">The combat context.</param>
    /// <param name="setup">The builder of the state of a battle, which holds the settings.</param>
    public CombatReferenceReadService(CombatDbContext dbContext, BattleSetupService setup)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(setup);

        _dbContext = dbContext;
        _setup = setup;
    }

    /// <summary>
    /// Reads the references.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The behaviors, the rules of the targets, the conditions, the actions and the templates, each in the order of the administrator.</returns>
    public async Task<CombatReferencesDto> ReadAsync(CancellationToken cancellationToken)
    {
        int maxCycles = _setup.Settings().MaxCycles;
        List<BehaviorEntity> behaviors = await Ordered(_dbContext.Behaviors).ToListAsync(cancellationToken).ConfigureAwait(false);
        List<TargetRuleEntity> targetRules = await Ordered(_dbContext.TargetRules).ToListAsync(cancellationToken).ConfigureAwait(false);
        List<ScenarioConditionEntity> conditions = await Ordered(_dbContext.ScenarioConditions).ToListAsync(cancellationToken).ConfigureAwait(false);
        List<ScenarioActionEntity> actions = await Ordered(_dbContext.ScenarioActions).ToListAsync(cancellationToken).ConfigureAwait(false);
        List<ScenarioTemplateEntity> templates = await Ordered(_dbContext.ScenarioTemplates).ToListAsync(cancellationToken).ConfigureAwait(false);

        return new CombatReferencesDto(
            [.. behaviors.Select(Row)],
            [.. targetRules.Select(Row)],
            [.. conditions.Select(row => Condition(row, maxCycles)).OfType<ScenarioConditionDto>()],
            [.. actions.Where(row => ScenarioActionLogics.All.Contains(row.LogicCode)).Select(Action)],
            [.. templates.Select(row => new ScenarioTemplateDto(row.Code, row.NameKey, row.DescriptionKey, row.IsDefault))]);
    }

    private static IQueryable<TRow> Ordered<TRow>(DbSet<TRow> rows)
        where TRow : class, ICombatRuleRow =>
        rows.AsNoTracking().Where(row => !row.IsArchived).OrderBy(row => row.SortOrder).ThenBy(row => row.Id);

    private static CombatReferenceRowDto Row(ICombatRuleRow row) =>
        new(row.Code, row.NameKey, row.DescriptionKey, row.LogicCode);

    private static ScenarioConditionDto? Condition(ScenarioConditionEntity row, int maxCycles)
    {
        ScenarioValueRange? range = ScenarioValueRanges.Of(row.LogicCode, maxCycles);

        return range is null
            ? null
            : new ScenarioConditionDto(row.Code, row.NameKey, row.DescriptionKey, range.Unit, range.Min, range.Max, ScenarioConditionLogics.AboutSquadron(row.LogicCode));
    }

    private static ScenarioActionDto Action(ScenarioActionEntity row) =>
        new(row.Code, row.NameKey, row.DescriptionKey, ScenarioActionLogics.ParametersOf(row.LogicCode), ScenarioActionLogics.PhaseOf(row.LogicCode));
}
