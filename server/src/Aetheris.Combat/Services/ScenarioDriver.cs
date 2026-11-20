using System.Text.Json;
using Aetheris.Combat.Configuration;
using Aetheris.Combat.Data;
using Aetheris.Combat.Data.Entities;
using Aetheris.Combat.Engine;
using Aetheris.Core.Time;
using Microsoft.EntityFrameworkCore;
using CombatSettings = Aetheris.Combat.Configuration.CombatSettings;

namespace Aetheris.Combat.Services;

/// <summary>
/// Lets the scenario of a fleet act for a side that did not answer in a phase (task 00067).
/// </summary>
/// <remarks>
/// <para>
/// A side is not there when the phase ends and its fleet has not said it is ready and has given no orders in the phase. The
/// scenario then acts once, at the end of the phase: at the end of the deployment the rules that apply a formation look at the
/// battle, and at the end of the orders every other rule does; the first rule that holds acts. A player who gives orders, or
/// says he is ready, is never overruled: the scenario does not look at his fleet.
/// </para>
/// <para>
/// What a rule asks for is written as the orders of the squadrons, the same rows a player writes, so the count of the segment
/// does not know where an order came from.
/// </para>
/// </remarks>
public sealed class ScenarioDriver
{
    private readonly CombatDbContext _dbContext;
    private readonly ScenarioService _scenarios;
    private readonly BattleSetupService _setup;
    private readonly BattleStateStore _states;
    private readonly FormationSwitcher _switcher;
    private readonly IGameClock _clock;

    /// <summary>
    /// Initializes a new instance of the <see cref="ScenarioDriver"/> class.
    /// </summary>
    /// <param name="dbContext">The combat context.</param>
    /// <param name="scenarios">The scenarios of the fleets.</param>
    /// <param name="setup">The builder of the state of a battle.</param>
    /// <param name="states">The kept states of the cycles.</param>
    /// <param name="switcher">The switch of the formations.</param>
    /// <param name="clock">The game clock.</param>
    public ScenarioDriver(
        CombatDbContext dbContext,
        ScenarioService scenarios,
        BattleSetupService setup,
        BattleStateStore states,
        FormationSwitcher switcher,
        IGameClock clock)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(scenarios);
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(states);
        ArgumentNullException.ThrowIfNull(switcher);
        ArgumentNullException.ThrowIfNull(clock);

        _dbContext = dbContext;
        _scenarios = scenarios;
        _setup = setup;
        _states = states;
        _switcher = switcher;
        _clock = clock;
    }

    /// <summary>
    /// Tells whether the scenario acts for a fleet that did not answer in a phase.
    /// </summary>
    /// <param name="fleet">The fleet.</param>
    /// <param name="phaseStart">The moment the phase began.</param>
    /// <returns><see langword="true"/> when the fleet is not ready and has given no order since the phase began.</returns>
    public static bool IsAbsent(CombatFleetEntity fleet, DateTimeOffset phaseStart)
    {
        ArgumentNullException.ThrowIfNull(fleet);

        // The enemy of a training battle is never there: its scenario acts for it in every phase, whatever it said about being ready.
        return TrainingKeeper.IsEnemy(fleet.PlayerId) || (!fleet.Ready && (fleet.LastOrderAt is null || fleet.LastOrderAt < phaseStart));
    }

    /// <summary>
    /// Acts at the end of the deployment: a fleet that is absent applies the formation its first rule of that kind names.
    /// </summary>
    /// <param name="battle">The battle, in its deployment.</param>
    /// <param name="phaseStart">The moment the deployment began.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A task that completes when the formations are switched.</returns>
    public async Task ActInDeploymentAsync(CombatBattleEntity battle, DateTimeOffset phaseStart, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(battle);

        foreach (CombatFleetEntity fleet in await AbsentAsync(battle, phaseStart, cancellationToken).ConfigureAwait(false))
        {
            BattleState? state = await _states.ReadAsync(battle.Id, battle.Cycle, cancellationToken).ConfigureAwait(false);

            if (state is null)
            {
                continue;
            }

            (IReadOnlyList<ScenarioAction> actions, _, _) = await EvaluateAsync(battle, fleet, state, ScenarioPhase.Deploy, cancellationToken).ConfigureAwait(false);
            ScenarioAction? apply = actions.FirstOrDefault(action => action.Logic == ScenarioActionLogics.ApplyFormation && action.FormationId is not null);

            if (apply is not null)
            {
                await _switcher.SwitchAsync(battle, fleet, apply.FormationId!.Value, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// Acts at the end of the orders: a fleet that is absent gets the orders its first rule that holds asks for.
    /// </summary>
    /// <param name="battle">The battle, at the end of its orders.</param>
    /// <param name="phaseStart">The moment the orders began.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A task that completes when the orders are written.</returns>
    public async Task ActInOrdersAsync(CombatBattleEntity battle, DateTimeOffset phaseStart, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(battle);

        List<CombatFleetEntity> absent = await AbsentAsync(battle, phaseStart, cancellationToken).ConfigureAwait(false);

        if (absent.Count == 0)
        {
            return;
        }

        BattleState? state = await _states.ReadAsync(battle.Id, battle.Cycle, cancellationToken).ConfigureAwait(false);

        if (state is null)
        {
            return;
        }

        List<CombatSquadronEntity> squadrons = await _dbContext.Squadrons.AsNoTracking()
            .Where(entry => entry.BattleId == battle.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        BattleLogic logic = await _setup.ReadLogicAsync(cancellationToken).ConfigureAwait(false);
        BattleState composed = BattleSetupService.Compose(state, squadrons, logic);
        DateTimeOffset now = _clock.GameNow;

        foreach (CombatFleetEntity fleet in absent)
        {
            (IReadOnlyList<ScenarioAction> actions, IReadOnlyDictionary<long, long> battleOfFormation, _) =
                await EvaluateAsync(battle, fleet, composed, ScenarioPhase.Orders, cancellationToken).ConfigureAwait(false);

            IReadOnlyDictionary<long, CombatOrderDocument> documents = ScenarioOrders.Documents(actions, composed, battleOfFormation);

            // The enemy of a training battle has nobody to command it: it goes for the nearest ship of the player.
            if (TrainingKeeper.IsEnemy(fleet.PlayerId))
            {
                documents = ScenarioOrders.WithAdvance(documents, composed, checked((int)fleet.SideId), battleOfFormation.Values);
            }

            foreach ((long squadronId, CombatOrderDocument document) in documents)
            {
                string json = JsonSerializer.Serialize(document);
                CombatOrderEntity? kept = await _dbContext.Orders
                    .SingleOrDefaultAsync(entry => entry.BattleId == battle.Id && entry.Cycle == battle.Cycle && entry.SquadronId == squadronId, cancellationToken)
                    .ConfigureAwait(false);

                if (kept is null)
                {
                    _dbContext.Orders.Add(new CombatOrderEntity
                    {
                        BattleId = battle.Id,
                        Cycle = battle.Cycle,
                        SquadronId = squadronId,
                        OrderJson = json,
                        CreatedAt = now,
                        PlayerId = fleet.PlayerId,
                    });
                }
                else
                {
                    kept.OrderJson = json;
                    kept.CreatedAt = now;
                }
            }
        }

        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<List<CombatFleetEntity>> AbsentAsync(CombatBattleEntity battle, DateTimeOffset phaseStart, CancellationToken cancellationToken)
    {
        List<CombatFleetEntity> fleets = await _dbContext.CombatFleets
            .Where(entry => entry.BattleId == battle.Id && entry.LeftCycle == null && entry.EnteredCycle <= battle.Cycle)
            .OrderBy(entry => entry.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return [.. fleets.Where(fleet => IsAbsent(fleet, phaseStart))];
    }

    /// <summary>
    /// Looks at the battle for the side of a fleet and asks the rules of the fleet what to do.
    /// </summary>
    private async Task<(IReadOnlyList<ScenarioAction> Actions, IReadOnlyDictionary<long, long> BattleOfFormation, IReadOnlyDictionary<long, long> FormationOfSquadron)> EvaluateAsync(
        CombatBattleEntity battle,
        CombatFleetEntity fleet,
        BattleState state,
        ScenarioPhase phase,
        CancellationToken cancellationToken)
    {
        List<CombatSquadronEntity> rows = await _dbContext.Squadrons.AsNoTracking()
            .Where(entry => entry.BattleId == battle.Id && entry.FleetId == fleet.FleetId && entry.FormationSquadronId != null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        Dictionary<long, long> formationOfSquadron = rows.ToDictionary(row => row.Id, row => row.FormationSquadronId!.Value);
        Dictionary<long, long> battleOfFormation = rows.ToDictionary(row => row.FormationSquadronId!.Value, row => row.Id);
        IReadOnlyList<ScenarioRule> rules = await _scenarios.ReadRulesForBattleAsync(fleet.FleetId, cancellationToken).ConfigureAwait(false);
        CombatSettings settings = _setup.Settings();
        ScenarioContext context = ScenarioContextBuilder.Build(state, checked((int)fleet.SideId), formationOfSquadron, settings.ToEngine());
        IReadOnlyList<ScenarioAction> actions = ScenarioRuleEngine.Evaluate(rules, context, phase, [.. battleOfFormation.Keys]);

        return (actions, battleOfFormation, formationOfSquadron);
    }
}
