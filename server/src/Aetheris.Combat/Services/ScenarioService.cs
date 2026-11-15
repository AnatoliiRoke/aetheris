using System.Text.Json;
using Aetheris.Combat.Api;
using Aetheris.Combat.Configuration;
using Aetheris.Combat.Data;
using Aetheris.Combat.Data.Entities;
using Aetheris.Core.Errors;
using Aetheris.Core.Time;
using Aetheris.Fleet;
using Aetheris.Fleet.Api;
using Microsoft.EntityFrameworkCore;
using CombatSettings = Aetheris.Combat.Configuration.CombatSettings;

namespace Aetheris.Combat.Services;

/// <summary>
/// The scenario of a fleet (task 00067): the rules a fleet fights by when its player is not there.
/// </summary>
/// <remarks>
/// <para>
/// A scenario is the ordered list of rules of a fleet and the version the player saves against. The formation of the fleet
/// is not part of it: the default formation (task 00071) gives the squadrons and their places. A fleet that has no scenario
/// of its own acts by the default template without a row being written; the row appears on the first read or save.
/// </para>
/// <para>
/// Every number of a rule is the number the player wrote, and every condition and action is a row of the reference, so the
/// service holds no threshold. The rules are checked against the conditions and the actions that the engine of the rules can
/// evaluate, against the formations and the squadrons of the fleet, and against the limit of the settings.
/// </para>
/// </remarks>
public sealed class ScenarioService
{

    private readonly CombatDbContext _dbContext;
    private readonly CombatUnitOfWork _unitOfWork;
    private readonly IFleetModule _fleets;
    private readonly BattleSetupService _setup;
    private readonly IGameClock _clock;

    /// <summary>
    /// Initializes a new instance of the <see cref="ScenarioService"/> class.
    /// </summary>
    /// <param name="dbContext">The combat context.</param>
    /// <param name="unitOfWork">The transaction of the module.</param>
    /// <param name="fleets">The fleet contract: the owner and the formations.</param>
    /// <param name="setup">The setup of the battles: the settings.</param>
    /// <param name="clock">The game clock.</param>
    public ScenarioService(
        CombatDbContext dbContext,
        CombatUnitOfWork unitOfWork,
        IFleetModule fleets,
        BattleSetupService setup,
        IGameClock clock)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(fleets);
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(clock);

        _dbContext = dbContext;
        _unitOfWork = unitOfWork;
        _fleets = fleets;
        _setup = setup;
        _clock = clock;
    }

    /// <summary>
    /// Reads the scenario of a fleet of a player. A fleet that has none gets the default template first.
    /// </summary>
    /// <param name="playerId">The player.</param>
    /// <param name="fleetId">The fleet.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The scenario.</returns>
    public Task<ScenarioDto> GetAsync(string playerId, long fleetId, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(playerId);

        return _unitOfWork.RunAsync(
            async () =>
            {
                await EnsureOwnerAsync(playerId, fleetId, cancellationToken).ConfigureAwait(false);
                CombatScenarioEntity scenario = await EnsureScenarioAsync(fleetId, cancellationToken).ConfigureAwait(false);

                return await DtoAsync(scenario, cancellationToken).ConfigureAwait(false);
            },
            cancellationToken);
    }

    /// <summary>
    /// Saves the rules of a scenario against the version the player read.
    /// </summary>
    /// <param name="playerId">The player.</param>
    /// <param name="fleetId">The fleet.</param>
    /// <param name="rules">The rules, in order. The positions are given again from one.</param>
    /// <param name="expectedVersion">The version the player read.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The scenario after the save.</returns>
    public Task<ScenarioDto> SaveAsync(
        string playerId,
        long fleetId,
        IReadOnlyList<ScenarioRuleDto> rules,
        int expectedVersion,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(playerId);
        ArgumentNullException.ThrowIfNull(rules);

        return _unitOfWork.RunAsync(
            async () =>
            {
                await EnsureOwnerAsync(playerId, fleetId, cancellationToken).ConfigureAwait(false);
                CombatScenarioEntity scenario = await LockedScenarioAsync(fleetId, cancellationToken).ConfigureAwait(false);

                if (scenario.Version != expectedVersion)
                {
                    throw new GameException(CombatErrorCodes.ScenarioConflict, "The scenario was changed since the player read it.");
                }

                List<CombatScenarioRuleEntity> written = await ValidatedAsync(fleetId, rules, cancellationToken).ConfigureAwait(false);

                await ReplaceRulesAsync(scenario, written, templateCode: null, cancellationToken).ConfigureAwait(false);

                return await DtoAsync(scenario, cancellationToken).ConfigureAwait(false);
            },
            cancellationToken);
    }

    /// <summary>
    /// Replaces the rules of a scenario with the rules of a template.
    /// </summary>
    /// <param name="playerId">The player.</param>
    /// <param name="fleetId">The fleet.</param>
    /// <param name="templateCode">The neutral code of the template.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The scenario after the change.</returns>
    public Task<ScenarioDto> ApplyTemplateAsync(string playerId, long fleetId, string templateCode, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(playerId);
        ArgumentException.ThrowIfNullOrEmpty(templateCode);

        return _unitOfWork.RunAsync(
            async () =>
            {
                await EnsureOwnerAsync(playerId, fleetId, cancellationToken).ConfigureAwait(false);
                CombatScenarioEntity scenario = await LockedScenarioAsync(fleetId, cancellationToken).ConfigureAwait(false);
                ScenarioTemplateEntity template = await _dbContext.ScenarioTemplates.AsNoTracking()
                    .SingleOrDefaultAsync(row => row.Code == templateCode && !row.IsArchived, cancellationToken)
                    .ConfigureAwait(false)
                    ?? throw new GameException(CombatErrorCodes.ScenarioTemplateUnknown, "The template does not exist.");

                await ReplaceRulesAsync(scenario, await CopyOfTemplateAsync(template.Id, fleetId, cancellationToken).ConfigureAwait(false), template.Code, cancellationToken).ConfigureAwait(false);

                return await DtoAsync(scenario, cancellationToken).ConfigureAwait(false);
            },
            cancellationToken);
    }

    /// <summary>
    /// Reads the rules of a fleet with the logical codes of their conditions and actions, for a battle. A fleet without a
    /// scenario gets the rules of the default template; nothing is written.
    /// </summary>
    /// <param name="fleetId">The fleet.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The rules, in order.</returns>
    public async Task<IReadOnlyList<ScenarioRule>> ReadRulesForBattleAsync(long fleetId, CancellationToken cancellationToken)
    {
        bool has = await _dbContext.Scenarios.AsNoTracking().AnyAsync(row => row.FleetId == fleetId, cancellationToken).ConfigureAwait(false);
        List<CombatScenarioRuleEntity> rows;

        if (has)
        {
            rows = await _dbContext.ScenarioRules.AsNoTracking()
                .Where(row => row.FleetId == fleetId)
                .OrderBy(row => row.Position)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
        }
        else
        {
            int? defaultId = await _dbContext.ScenarioTemplates.AsNoTracking()
                .Where(row => row.IsDefault && !row.IsArchived)
                .Select(row => (int?)row.Id)
                .FirstOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false);

            rows = defaultId is int id ? await CopyOfTemplateAsync(id, fleetId, cancellationToken).ConfigureAwait(false) : [];
        }

        return await ResolveAsync(rows, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Turns stored rules into rules with logical codes. A rule whose condition or action is not a row any more is left out.
    /// </summary>
    /// <param name="rows">The stored rules.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The rules the engine can evaluate.</returns>
    public async Task<IReadOnlyList<ScenarioRule>> ResolveAsync(IReadOnlyList<CombatScenarioRuleEntity> rows, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(rows);

        if (rows.Count == 0)
        {
            return [];
        }

        Dictionary<string, string> conditions = await _dbContext.ScenarioConditions.AsNoTracking()
            .ToDictionaryAsync(row => row.Code, row => row.LogicCode, cancellationToken)
            .ConfigureAwait(false);
        Dictionary<string, string> actions = await _dbContext.ScenarioActions.AsNoTracking()
            .ToDictionaryAsync(row => row.Code, row => row.LogicCode, cancellationToken)
            .ConfigureAwait(false);
        List<ScenarioRule> rules = [];

        foreach (CombatScenarioRuleEntity row in rows.OrderBy(entry => entry.Position))
        {
            if (conditions.TryGetValue(row.ConditionCode, out string? condition) && actions.TryGetValue(row.ActionCode, out string? action))
            {
                rules.Add(new ScenarioRule(
                    row.Position,
                    condition,
                    row.Operator,
                    row.Value,
                    action,
                    JsonSerializer.Deserialize<ScenarioActionParams>(row.ActionParamsJson) ?? new ScenarioActionParams()));
            }
        }

        return rules;
    }

    /// <summary>
    /// Starts a check of the scenario of a fleet: the fleet is the player's, and the last check was long enough ago.
    /// </summary>
    /// <param name="playerId">The player.</param>
    /// <param name="fleetId">The fleet.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A task that completes when the moment of the check is written.</returns>
    public Task BeginCheckAsync(string playerId, long fleetId, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(playerId);

        return _unitOfWork.RunAsync(
            async () =>
            {
                await EnsureOwnerAsync(playerId, fleetId, cancellationToken).ConfigureAwait(false);
                CombatScenarioEntity scenario = await LockedScenarioAsync(fleetId, cancellationToken).ConfigureAwait(false);
                DateTimeOffset now = _clock.GameNow;

                if (scenario.LastCheckAt is DateTimeOffset last && (now - last).TotalSeconds < _setup.Settings().ScenarioCheckIntervalSeconds)
                {
                    throw new GameException(CombatErrorCodes.ScenarioCheckTooSoon, "The scenario was checked a moment ago.");
                }

                scenario.LastCheckAt = now;

                return 0;
            },
            cancellationToken);
    }

    /// <summary>
    /// Refuses a fleet that is not the player's.
    /// </summary>
    private async Task EnsureOwnerAsync(string playerId, long fleetId, CancellationToken cancellationToken)
    {
        IReadOnlyList<BattleFleetDto> fleets = await _fleets.GetBattleFleetsAsync([fleetId], cancellationToken).ConfigureAwait(false);

        if (fleets.Count == 0 || !string.Equals(fleets[0].PlayerId, playerId, StringComparison.Ordinal))
        {
            throw new GameException(GameErrorCodes.NotYourObject, "The fleet is not the player's.");
        }
    }

    /// <summary>
    /// Finds the scenario of a fleet, or makes it from the default template.
    /// </summary>
    private async Task<CombatScenarioEntity> EnsureScenarioAsync(long fleetId, CancellationToken cancellationToken)
    {
        CombatScenarioEntity? scenario = await _dbContext.Scenarios.SingleOrDefaultAsync(row => row.FleetId == fleetId, cancellationToken).ConfigureAwait(false);

        if (scenario is not null)
        {
            return scenario;
        }

        return await LockedScenarioAsync(fleetId, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Locks the scenario of a fleet for the rest of the transaction. A fleet that has none gets the default template first;
    /// two requests of one fleet wait on the row, so a scenario is made once.
    /// </summary>
    private async Task<CombatScenarioEntity> LockedScenarioAsync(long fleetId, CancellationToken cancellationToken)
    {
        await _dbContext.Database
            .ExecuteSqlAsync($"INSERT INTO combat_scenario (fleet_id, updated_at, version) VALUES ({fleetId}, {_clock.GameNow}, 0) ON CONFLICT (fleet_id) DO NOTHING", cancellationToken)
            .ConfigureAwait(false);

        List<CombatScenarioEntity> rows = await _dbContext.Scenarios
            .FromSql($"SELECT * FROM combat_scenario WHERE fleet_id = {fleetId} FOR UPDATE")
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        CombatScenarioEntity scenario = rows[0];

        // A scenario that was just inserted has version zero: it takes the default template once.
        if (scenario.Version == 0)
        {
            ScenarioTemplateEntity? template = await _dbContext.ScenarioTemplates.AsNoTracking()
                .Where(row => row.IsDefault && !row.IsArchived)
                .FirstOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false);
            List<CombatScenarioRuleEntity> copy = template is null ? [] : await CopyOfTemplateAsync(template.Id, fleetId, cancellationToken).ConfigureAwait(false);

            _dbContext.ScenarioRules.AddRange(copy);
            scenario.TemplateCode = template?.Code;
            scenario.Version = 1;
            scenario.UpdatedAt = _clock.GameNow;
            await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return scenario;
    }

    private async Task<List<CombatScenarioRuleEntity>> CopyOfTemplateAsync(int templateId, long fleetId, CancellationToken cancellationToken) =>
        [
            .. (await _dbContext.ScenarioTemplateRules.AsNoTracking()
                    .Where(row => row.TemplateId == templateId)
                    .OrderBy(row => row.Position)
                    .ToListAsync(cancellationToken)
                    .ConfigureAwait(false))
                .Select(row => new CombatScenarioRuleEntity
                {
                    FleetId = fleetId,
                    Position = row.Position,
                    ConditionCode = row.ConditionCode,
                    Operator = row.Operator,
                    Value = row.Value,
                    ActionCode = row.ActionCode,
                    ActionParamsJson = row.ActionParamsJson,
                }),
        ];

    private async Task ReplaceRulesAsync(
        CombatScenarioEntity scenario,
        List<CombatScenarioRuleEntity> rules,
        string? templateCode,
        CancellationToken cancellationToken)
    {
        await _dbContext.ScenarioRules.Where(row => row.FleetId == scenario.FleetId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        _dbContext.ScenarioRules.AddRange(rules);
        scenario.TemplateCode = templateCode;
        scenario.Version++;
        scenario.UpdatedAt = _clock.GameNow;
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// The moment the next check is allowed, or nothing when one may start now.
    /// </summary>
    private DateTimeOffset? CheckAvailableAt(CombatScenarioEntity scenario)
    {
        if (scenario.LastCheckAt is not DateTimeOffset last)
        {
            return null;
        }

        DateTimeOffset next = last.AddSeconds(_setup.Settings().ScenarioCheckIntervalSeconds);

        return next > _clock.GameNow ? next : null;
    }

    private async Task<ScenarioDto> DtoAsync(CombatScenarioEntity scenario, CancellationToken cancellationToken)
    {
        List<CombatScenarioRuleEntity> rows = await _dbContext.ScenarioRules.AsNoTracking()
            .Where(row => row.FleetId == scenario.FleetId)
            .OrderBy(row => row.Position)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new ScenarioDto(
            scenario.FleetId,
            scenario.TemplateCode,
            scenario.Version,
            _setup.Settings().ScenarioRuleMax,
            [
                .. rows.Select(row => new ScenarioRuleDto(
                    row.Position,
                    row.ConditionCode,
                    row.Operator,
                    row.Value,
                    row.ActionCode,
                    JsonSerializer.Deserialize<ScenarioActionParams>(row.ActionParamsJson))),
            ],
            scenario.UpdatedAt,
            CheckAvailableAt(scenario));
    }

    /// <summary>
    /// Checks the rules a player sent and turns them into rows. The first fault refuses the whole scenario.
    /// </summary>
    private async Task<List<CombatScenarioRuleEntity>> ValidatedAsync(long fleetId, IReadOnlyList<ScenarioRuleDto> rules, CancellationToken cancellationToken)
    {
        CombatSettings settings = _setup.Settings();

        if (rules.Count > settings.ScenarioRuleMax)
        {
            throw new GameException(CombatErrorCodes.ScenarioRuleLimit, "The scenario has more rules than the settings allow.");
        }

        Dictionary<string, ScenarioConditionEntity> conditions = await _dbContext.ScenarioConditions.AsNoTracking()
            .Where(row => !row.IsArchived)
            .ToDictionaryAsync(row => row.Code, cancellationToken)
            .ConfigureAwait(false);
        Dictionary<string, ScenarioActionEntity> actions = await _dbContext.ScenarioActions.AsNoTracking()
            .Where(row => !row.IsArchived)
            .ToDictionaryAsync(row => row.Code, cancellationToken)
            .ConfigureAwait(false);
        HashSet<string> behaviors = await _dbContext.Behaviors.AsNoTracking().Where(row => !row.IsArchived).Select(row => row.Code).ToHashSetAsync(cancellationToken).ConfigureAwait(false);
        HashSet<string> targetRules = await _dbContext.TargetRules.AsNoTracking().Where(row => !row.IsArchived).Select(row => row.Code).ToHashSetAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<BattleFormationDto> formations = await _fleets.GetBattleFormationsAsync(fleetId, cancellationToken).ConfigureAwait(false);
        HashSet<long> formationIds = [.. formations.Select(formation => formation.Id)];
        HashSet<long> squadronIds = [.. formations.SelectMany(formation => formation.Squadrons).Select(squadron => squadron.Id)];
        List<CombatScenarioRuleEntity> written = [];
        short position = 0;

        foreach (ScenarioRuleDto rule in rules)
        {
            if (!conditions.TryGetValue(rule.ConditionCode ?? string.Empty, out ScenarioConditionEntity? condition)
                || !actions.TryGetValue(rule.ActionCode ?? string.Empty, out ScenarioActionEntity? action)
                || !ScenarioConditionLogics.All.Contains(condition.LogicCode)
                || !ScenarioActionLogics.All.Contains(action.LogicCode)
                || !ScenarioOperators.All.Contains(rule.Operator ?? string.Empty)
                || !ValueFits(condition.LogicCode, rule.Value, settings.MaxCycles))
            {
                throw Invalid();
            }

            ScenarioActionParams parameters = rule.ActionParams ?? new ScenarioActionParams();

            CheckParameters(action.LogicCode, condition.LogicCode, parameters, formationIds, squadronIds, behaviors, targetRules);
            written.Add(new CombatScenarioRuleEntity
            {
                FleetId = fleetId,
                Position = ++position,
                ConditionCode = condition.Code,
                Operator = rule.Operator!,
                Value = rule.Value,
                ActionCode = action.Code,
                ActionParamsJson = JsonSerializer.Serialize(parameters),
            });
        }

        return written;
    }

    private static GameException Invalid() => new(CombatErrorCodes.ScenarioRuleInvalid, "A rule of the scenario cannot be used.");

    /// <summary>
    /// A number must fit what its condition measures: a share is from zero to a hundred, a flag is zero or one, the cycle is
    /// inside the cycles of a battle and a ratio is not negative.
    /// </summary>
    private static bool ValueFits(string conditionLogic, double value, int maxCycles)
    {
        if (!double.IsFinite(value))
        {
            return false;
        }

        ScenarioValueRange? range = ScenarioValueRanges.Of(conditionLogic, maxCycles);

        if (range is null || value < range.Min || value > range.Max)
        {
            return false;
        }

        // A flag is exactly zero or one.
        return range.Unit != ScenarioValueRanges.FlagUnit || value is 0 or 1;
    }

    private static void CheckParameters(
        string actionLogic,
        string conditionLogic,
        ScenarioActionParams parameters,
        IReadOnlySet<long> formationIds,
        IReadOnlySet<long> squadronIds,
        IReadOnlySet<string> behaviors,
        IReadOnlySet<string> targetRules)
    {
        if (actionLogic == ScenarioActionLogics.ApplyFormation && (parameters.FormationId is not long formationId || !formationIds.Contains(formationId)))
        {
            throw Invalid();
        }

        if (actionLogic == ScenarioActionLogics.SetBehavior && (parameters.BehaviorCode is null || !behaviors.Contains(parameters.BehaviorCode)))
        {
            throw Invalid();
        }

        if (actionLogic == ScenarioActionLogics.SetTargetRule && (parameters.TargetRuleCode is null || !targetRules.Contains(parameters.TargetRuleCode)))
        {
            throw Invalid();
        }

        if (ScenarioActionLogics.OnSquadron(actionLogic))
        {
            // A squadron is named, or the condition is about squadrons and names them itself.
            if (parameters.SquadronId is long squadronId ? !squadronIds.Contains(squadronId) : !ScenarioConditionLogics.AboutSquadron(conditionLogic))
            {
                throw Invalid();
            }
        }
    }
}
