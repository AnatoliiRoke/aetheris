using Aetheris.Combat.Api;
using Aetheris.Combat.Data;
using Aetheris.Combat.Data.Entities;
using Aetheris.Core.Data;
using Aetheris.Core.Text;
using Microsoft.EntityFrameworkCore;

namespace Aetheris.Combat.Services;

/// <summary>
/// Fills the target rules and the behaviors that the starting data names and the database
/// does not have yet (task 00062). A row that is already there keeps its logical code.
/// </summary>
public sealed class CombatBootstrapService
{
    private readonly CombatDbContext _dbContext;
    private readonly ILocalizationTexts _texts;
    private readonly ICodeSequence _codes;

    /// <summary>
    /// Initializes a new instance of the <see cref="CombatBootstrapService"/> class.
    /// </summary>
    /// <param name="dbContext">The context of the module.</param>
    /// <param name="texts">The texts of the game data.</param>
    /// <param name="codes">The counters of the neutral codes.</param>
    public CombatBootstrapService(CombatDbContext dbContext, ILocalizationTexts texts, ICodeSequence codes)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(texts);
        ArgumentNullException.ThrowIfNull(codes);

        _dbContext = dbContext;
        _texts = texts;
        _codes = codes;
    }

    /// <summary>
    /// Adds the missing rows and the missing texts, and raises the counters above the file.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A task that completes when the rows are in place.</returns>
    public async Task EnsureAsync(CancellationToken cancellationToken = default)
    {
        CombatSeedFile seed = CombatReferenceSeed.Load();

        await AddMissingAsync(_dbContext.TargetRules, seed.TargetRules, CombatTextKeys.TargetRule, cancellationToken).ConfigureAwait(false);
        await AddMissingAsync(_dbContext.Behaviors, seed.Behaviors, CombatTextKeys.Behavior, cancellationToken).ConfigureAwait(false);

        await AddMissingAsync(_dbContext.ScenarioConditions, seed.ScenarioConditions, CombatTextKeys.ScenarioCondition, cancellationToken).ConfigureAwait(false);
        await AddMissingAsync(_dbContext.ScenarioActions, seed.ScenarioActions, CombatTextKeys.ScenarioAction, cancellationToken).ConfigureAwait(false);
        await AddMissingTemplatesAsync(seed, cancellationToken).ConfigureAwait(false);

        await SeedCodeRules.RaiseAsync(_codes, CombatTextKeys.TargetRuleGroup, seed.TargetRules.Select(row => row.Code), cancellationToken).ConfigureAwait(false);
        await SeedCodeRules.RaiseAsync(_codes, CombatTextKeys.BehaviorGroup, seed.Behaviors.Select(row => row.Code), cancellationToken).ConfigureAwait(false);
        await SeedCodeRules.RaiseAsync(_codes, CombatTextKeys.ScenarioConditionGroup, seed.ScenarioConditions.Select(row => row.Code), cancellationToken).ConfigureAwait(false);
        await SeedCodeRules.RaiseAsync(_codes, CombatTextKeys.ScenarioActionGroup, seed.ScenarioActions.Select(row => row.Code), cancellationToken).ConfigureAwait(false);
        await SeedCodeRules.RaiseAsync(_codes, CombatTextKeys.ScenarioTemplateGroup, seed.ScenarioTemplates.Select(row => row.Code), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Adds the templates of the scenarios the database does not have and their rules. A template that exists is not
    /// touched, so a change of the admin panel stays; the rules of a template that exists are not written again.
    /// </summary>
    private async Task AddMissingTemplatesAsync(CombatSeedFile seed, CancellationToken cancellationToken)
    {
        List<CombatSeedRule> asRules =
        [
            .. seed.ScenarioTemplates.Select(template => new CombatSeedRule(template.Code, template.LogicCode, template.SortOrder, template.Name, template.Description)),
        ];
        HashSet<string> existing = await _dbContext.ScenarioTemplates.AsNoTracking()
            .Select(row => row.Code)
            .ToHashSetAsync(cancellationToken)
            .ConfigureAwait(false);
        List<CombatSeedTemplate> added = [.. seed.ScenarioTemplates.Where(template => !existing.Contains(template.Code))];

        await AddMissingAsync(_dbContext.ScenarioTemplates, asRules, CombatTextKeys.ScenarioTemplate, cancellationToken).ConfigureAwait(false);

        if (added.Count == 0)
        {
            return;
        }

        Dictionary<string, int> ids = await _dbContext.ScenarioTemplates
            .Where(row => added.Select(template => template.Code).Contains(row.Code))
            .ToDictionaryAsync(row => row.Code, row => row.Id, cancellationToken)
            .ConfigureAwait(false);

        foreach (ScenarioTemplateEntity row in await _dbContext.ScenarioTemplates.Where(row => ids.Values.Contains(row.Id)).ToListAsync(cancellationToken).ConfigureAwait(false))
        {
            row.IsDefault = added.Single(template => template.Code == row.Code).IsDefault;
        }

        foreach (CombatSeedTemplate template in added)
        {
            short position = 0;

            foreach (CombatSeedTemplateRule rule in template.Rules)
            {
                _dbContext.ScenarioTemplateRules.Add(new ScenarioTemplateRuleEntity
                {
                    TemplateId = ids[template.Code],
                    Position = ++position,
                    ConditionCode = rule.Condition,
                    Operator = rule.Operator,
                    Value = rule.Value,
                    ActionCode = rule.Action,
                    ActionParamsJson = System.Text.Json.JsonSerializer.Serialize(rule.Params ?? new ScenarioActionParams()),
                });
            }
        }

        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task AddMissingAsync<TRow>(
        DbSet<TRow> rows,
        IReadOnlyList<CombatSeedRule> seedRows,
        string prefix,
        CancellationToken cancellationToken)
        where TRow : class, ICombatRuleRow, new()
    {
        HashSet<string> existing = await rows.AsNoTracking()
            .Select(row => row.Code)
            .ToHashSetAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (CombatSeedRule seedRow in seedRows)
        {
            if (existing.Contains(seedRow.Code))
            {
                continue;
            }

            rows.Add(new TRow
            {
                Code = seedRow.Code,
                LogicCode = seedRow.LogicCode,
                NameKey = CombatTextKeys.Name(prefix, seedRow.Code),
                DescriptionKey = CombatTextKeys.Description(prefix, seedRow.Code),
                SortOrder = seedRow.SortOrder,
            });
        }

        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        List<LocalizationTextEntry> entries = [];

        foreach (CombatSeedRule seedRow in seedRows)
        {
            string nameKey = CombatTextKeys.Name(prefix, seedRow.Code);
            string descriptionKey = CombatTextKeys.Description(prefix, seedRow.Code);

            foreach (KeyValuePair<string, string> text in seedRow.Name)
            {
                entries.Add(new LocalizationTextEntry(nameKey, text.Key, text.Value));
            }

            foreach (KeyValuePair<string, string> text in seedRow.Description)
            {
                entries.Add(new LocalizationTextEntry(descriptionKey, text.Key, text.Value));
            }
        }

        await _texts.AddMissingAsync(entries, CombatReferenceSeed.SeedAuthor, cancellationToken).ConfigureAwait(false);
    }
}
