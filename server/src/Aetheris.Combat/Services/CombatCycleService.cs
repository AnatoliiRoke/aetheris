using System.Globalization;
using System.Text.Json;
using Aetheris.Combat.Configuration;
using Aetheris.Combat.Data;
using Aetheris.Combat.Data.Entities;
using Aetheris.Combat.Engine;
using Aetheris.Core.Scheduling;
using Aetheris.Core.Time;
using Aetheris.Fleet.Abstractions;
using Microsoft.EntityFrameworkCore;
using CombatSettings = Aetheris.Combat.Configuration.CombatSettings;

namespace Aetheris.Combat.Services;

/// <summary>
/// The life of a battle (task 00065): it deploys, takes the orders of the sides, counts a segment of the
/// cycle, takes the orders again, and ends. The moments are events of the scheduler: no timer polls.
/// </summary>
/// <remarks>
/// <para>
/// A phase ends at the moment the event of the scheduler runs, or at once when every side is ready; the
/// event of a phase that is already over is ignored, because its payload names the phase and the cycle.
/// </para>
/// <para>
/// The state of the engine is kept at the start of every cycle. A segment is counted from that state and
/// the orders of the cycle, so counting it again gives the same result.
/// </para>
/// </remarks>
public sealed class CombatCycleService : ICombatCycleService
{
    /// <summary>The type of the event that ends a phase.</summary>
    public const string PhaseEndEventType = "combat.phase_end";

    /// <summary>The event that tells the players the battle began.</summary>
    public const string StartedEvent = "combat.started";

    /// <summary>The event that tells the players a phase changed.</summary>
    public const string PhaseChangedEvent = "combat.phase_changed";

    /// <summary>The event that tells the players a segment is counted.</summary>
    public const string SegmentReadyEvent = "combat.segment_ready";

    /// <summary>The event that tells the players the battle is over.</summary>
    public const string FinishedEvent = "combat.finished";

    private readonly CombatDbContext _dbContext;
    private readonly IEventScheduler _scheduler;
    private readonly IGameClock _clock;
    private readonly BattleSetupService _setup;
    private readonly BattleStateStore _states;
    private readonly IEngagementPause _pause;
    private readonly ICombatResultSink _results;
    private readonly ICombatNotifier _notifier;
    private readonly ScenarioDriver _scenarios;
    private readonly TrainingKeeper _training;

    /// <summary>
    /// Initializes a new instance of the <see cref="CombatCycleService"/> class.
    /// </summary>
    /// <param name="dbContext">The combat context.</param>
    /// <param name="scheduler">The scheduler of the events.</param>
    /// <param name="clock">The game clock.</param>
    /// <param name="setup">The builder of the state of a battle.</param>
    /// <param name="states">The kept states of the cycles.</param>
    /// <param name="pause">Brings the fleets out of the battle when it ends.</param>
    /// <param name="results">What happens when a battle ends.</param>
    /// <param name="notifier">Tells the players that something changed.</param>
    /// <param name="scenarios">Acts for the sides that are not there.</param>
    /// <param name="training">Keeps the session of a training battle.</param>
    public CombatCycleService(
        CombatDbContext dbContext,
        IEventScheduler scheduler,
        IGameClock clock,
        BattleSetupService setup,
        BattleStateStore states,
        IEngagementPause pause,
        ICombatResultSink results,
        ICombatNotifier notifier,
        ScenarioDriver scenarios,
        TrainingKeeper training)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(scheduler);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(states);
        ArgumentNullException.ThrowIfNull(pause);
        ArgumentNullException.ThrowIfNull(results);
        ArgumentNullException.ThrowIfNull(notifier);
        ArgumentNullException.ThrowIfNull(scenarios);
        ArgumentNullException.ThrowIfNull(training);

        _dbContext = dbContext;
        _scheduler = scheduler;
        _clock = clock;
        _setup = setup;
        _states = states;
        _pause = pause;
        _results = results;
        _notifier = notifier;
        _scenarios = scenarios;
        _training = training;
    }

    /// <summary>
    /// The key an event of a phase is kept under, so the same phase of the same cycle is planned once and can be cancelled.
    /// </summary>
    /// <param name="battleId">The battle.</param>
    /// <param name="phase">The phase.</param>
    /// <param name="cycle">The cycle.</param>
    /// <returns>The key.</returns>
    public static string DedupeKey(long battleId, string phase, int cycle) =>
        "combat:" + battleId.ToString(CultureInfo.InvariantCulture) + ":" + phase + ":" + cycle.ToString(CultureInfo.InvariantCulture);

    /// <inheritdoc />
    public async Task StartAsync(long battleId, CancellationToken cancellationToken)
    {
        // The battle and its fleets were staged by the factory in this transaction; the reads below see them once they are saved.
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        CombatBattleEntity? battle = await _dbContext.Battles
            .SingleOrDefaultAsync(entry => entry.Id == battleId, cancellationToken)
            .ConfigureAwait(false);

        if (battle is null)
        {
            return;
        }

        CombatSettings settings = _setup.Settings();
        List<CombatFleetEntity> fleets = await _dbContext.CombatFleets
            .Where(entry => entry.BattleId == battleId && entry.EnteredCycle <= battle.Cycle && entry.LeftCycle == null)
            .OrderBy(entry => entry.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        BattleState state = await EnterFleetsAsync(battle, fleets, null, settings, cancellationToken).ConfigureAwait(false);
        await _states.WriteAsync(battle.Id, battle.Cycle, state, cancellationToken).ConfigureAwait(false);
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await BeginPhaseAsync(battle, BattlePhases.Deploy, settings.DeploySeconds, cancellationToken).ConfigureAwait(false);
        await NotifyAsync(battle.Id, StartedEvent, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Ends the phase the event names, or does nothing when that phase is already over.
    /// </summary>
    /// <param name="payload">What the event holds: the battle, the phase and the cycle.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A task that completes when the next phase is planned or the battle is over.</returns>
    public async Task AdvanceAsync(PhaseEndPayload payload, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(payload);

        CombatBattleEntity? battle = await LockAsync(payload.BattleId, cancellationToken).ConfigureAwait(false);

        // An event of a phase that is over, or of a battle that is finished, does nothing.
        if (battle is null
            || battle.State != BattleStates.Active
            || battle.Phase != payload.Phase
            || battle.Cycle != payload.Cycle)
        {
            return;
        }

        await EndPhaseAsync(battle, cancellationToken).ConfigureAwait(false);
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Ends the current phase of a battle at once: every side said it is ready. The event that was planned for the end of the phase is cancelled.
    /// </summary>
    /// <param name="battleId">The battle.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A task that completes when the next phase is planned or the battle is over.</returns>
    public async Task EndNowAsync(long battleId, CancellationToken cancellationToken)
    {
        CombatBattleEntity? battle = await LockAsync(battleId, cancellationToken).ConfigureAwait(false);

        if (battle is null || battle.State != BattleStates.Active)
        {
            return;
        }

        await _scheduler.CancelPendingAsync(DedupeKey(battle.Id, battle.Phase, battle.Cycle), cancellationToken).ConfigureAwait(false);
        await EndPhaseAsync(battle, cancellationToken).ConfigureAwait(false);
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// The moment the current phase began: its planned end less its length.
    /// </summary>
    private static DateTimeOffset PhaseStart(CombatBattleEntity battle, int phaseSeconds)
    {
        return battle.PhaseEndsAt - TimeSpan.FromSeconds(phaseSeconds);
    }

    private async Task EndPhaseAsync(CombatBattleEntity battle, CancellationToken cancellationToken)
    {
        CombatSettings settings = _setup.Settings();

        if (battle.Phase == BattlePhases.Deploy)
        {
            // A side that did not answer in the deployment gets the formation its scenario names.
            await _scenarios.ActInDeploymentAsync(battle, PhaseStart(battle, settings.DeploySeconds), cancellationToken).ConfigureAwait(false);
            await FinishDeploymentAsync(battle, settings, cancellationToken).ConfigureAwait(false);
            await BeginPhaseAsync(battle, BattlePhases.Orders, settings.PauseSeconds, cancellationToken).ConfigureAwait(false);

            return;
        }

        if (battle.Phase == BattlePhases.Orders)
        {
            // A side that did not answer in the orders gets the orders its scenario asks for.
            await _scenarios.ActInOrdersAsync(battle, PhaseStart(battle, settings.PauseSeconds), cancellationToken).ConfigureAwait(false);
            await ResolveAsync(battle, settings, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// The deployment is over: the ships stand where the squadrons were put, and the state of the start of the cycle is kept again.
    /// </summary>
    private async Task FinishDeploymentAsync(CombatBattleEntity battle, CombatSettings settings, CancellationToken cancellationToken)
    {
        BattleState state = await _states.ReadAsync(battle.Id, battle.Cycle, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException("The battle has no state for its cycle.");
        List<CombatSquadronEntity> squadrons = await _dbContext.Squadrons.AsNoTracking()
            .Where(entry => entry.BattleId == battle.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        Dictionary<long, DeploymentZone> zones = await _setup.ReadZonesAsync(battle.Id, cancellationToken).ConfigureAwait(false);
        Dictionary<long, DeploymentZone> entryZones = await _setup.ReadEntryZonesAsync(battle.Id, cancellationToken).ConfigureAwait(false);
        BattleLogic logic = await _setup.ReadLogicAsync(cancellationToken).ConfigureAwait(false);

        state = BattleSetupService.Compose(state, squadrons, logic);
        state = state with { Ships = BattleSetupService.Place(state.Ships, squadrons, zones, entryZones, settings) };
        await _states.WriteAsync(battle.Id, battle.Cycle, state, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Counts the segment of the cycle from its kept state and its orders, keeps the result, and either
    /// begins the orders of the next cycle or ends the battle.
    /// </summary>
    private async Task ResolveAsync(CombatBattleEntity battle, CombatSettings settings, CancellationToken cancellationToken)
    {
        BattleState state = await _states.ReadAsync(battle.Id, battle.Cycle, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException("The battle has no state for its cycle.");
        List<CombatSquadronEntity> squadrons = await _dbContext.Squadrons.AsNoTracking()
            .Where(entry => entry.BattleId == battle.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        List<CombatOrderEntity> orders = await _dbContext.Orders.AsNoTracking()
            .Where(entry => entry.BattleId == battle.Id && entry.Cycle == battle.Cycle)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        BattleLogic logic = await _setup.ReadLogicAsync(cancellationToken).ConfigureAwait(false);

        // A squadron without an order keeps the one it had; the membership comes from the rows.
        state = BattleSetupService.Compose(state, squadrons, logic);
        state = ApplyOrders(state, orders, logic);

        Aetheris.Combat.Engine.CombatSettings engine = settings.ToEngine();
        SegmentResult segment = SegmentSimulator.Run(state, new SegmentInput(settings.SegmentSeconds), engine);

        _dbContext.Segments.Add(new CombatSegmentEntity
        {
            BattleId = battle.Id,
            Cycle = battle.Cycle,
            TracksJson = JsonSerializer.Serialize(segment.Tracks),
            LogJson = JsonSerializer.Serialize(segment.Log),
            Outcome = segment.Outcome.Kind,
        });

        BattleState next = CycleEnd.Apply(segment.NewState, engine) with { Cycle = battle.Cycle + 1 };
        bool limit = next.Cycle >= settings.MaxCycles;

        if (segment.Outcome.Kind != OutcomeKinds.Continue || limit)
        {
            await _states.WriteAsync(battle.Id, next.Cycle, next, cancellationToken).ConfigureAwait(false);
            battle.Cycle = next.Cycle;
            await FinishAsync(battle, next, segment.Outcome, limit, cancellationToken).ConfigureAwait(false);

            return;
        }

        battle.Cycle = next.Cycle;
        next = await EnterReinforcementsAsync(battle, next, settings, cancellationToken).ConfigureAwait(false);
        await _states.WriteAsync(battle.Id, next.Cycle, next, cancellationToken).ConfigureAwait(false);
        await BeginPhaseAsync(battle, BattlePhases.Orders, settings.PauseSeconds, cancellationToken).ConfigureAwait(false);
        await NotifyAsync(battle.Id, SegmentReadyEvent, cancellationToken).ConfigureAwait(false);
    }

    private static BattleState ApplyOrders(BattleState state, IReadOnlyCollection<CombatOrderEntity> orders, BattleLogic logic)
    {
        if (orders.Count == 0)
        {
            return state;
        }

        Dictionary<long, CombatOrderDocument> byId = [];

        foreach (CombatOrderEntity entity in orders)
        {
            CombatOrderDocument? document = JsonSerializer.Deserialize<CombatOrderDocument>(entity.OrderJson);

            if (document is not null)
            {
                byId[entity.SquadronId] = document;
            }
        }

        return ApplyDocuments(state, byId, logic);
    }

    /// <summary>
    /// Puts the orders of the squadrons into the state. A squadron without a document keeps the order it has.
    /// </summary>
    /// <param name="state">The state.</param>
    /// <param name="byId">The documents, by the squadron.</param>
    /// <param name="logic">The logic codes of the behaviors and of the rules of the targets.</param>
    /// <returns>The state with the orders.</returns>
    public static BattleState ApplyDocuments(BattleState state, IReadOnlyDictionary<long, CombatOrderDocument> byId, BattleLogic logic)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(byId);
        ArgumentNullException.ThrowIfNull(logic);

        List<SquadronState> squadrons =
        [
            .. state.Squadrons.Select(squadron =>
            {
                if (!byId.TryGetValue(squadron.SquadronId, out CombatOrderDocument? document))
                {
                    return squadron;
                }

                SquadronOrder order = squadron.Order with
                {
                    Route = [.. (document.Route ?? []).Select(point => new Vec3(point.X, point.Y, 0))],
                    BehaviorLogic = document.BehaviorCode is null ? squadron.Order.BehaviorLogic : logic.Behavior(document.BehaviorCode),
                    TargetRuleLogic = document.TargetRuleCode is null ? squadron.Order.TargetRuleLogic : logic.TargetRule(document.TargetRuleCode),
                    FocusShipId = document.FocusShipId,
                    DroneCommand = new DroneCommand(document.DroneCommand, null),
                    Retreat = document.Retreat,
                };

                return squadron with { Order = order };
            }),
        ];

        return state with { Squadrons = squadrons };
    }

    /// <summary>
    /// The fleets that joined while the cycle was counted enter the field: their squadrons stand in the zone of their side.
    /// </summary>
    private async Task<BattleState> EnterReinforcementsAsync(
        CombatBattleEntity battle,
        BattleState state,
        CombatSettings settings,
        CancellationToken cancellationToken)
    {
        List<CombatFleetEntity> joined = await _dbContext.CombatFleets
            .Where(entry => entry.BattleId == battle.Id && entry.EnteredCycle == battle.Cycle && entry.LeftCycle == null)
            .OrderBy(entry => entry.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return joined.Count == 0
            ? state
            : await EnterFleetsAsync(battle, joined, state, settings, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Takes fleets into the battle: their squadrons from the default formation, their ships from the fleet,
    /// the rounds from the split of their holds, and the places in the zone of their side.
    /// </summary>
    private async Task<BattleState> EnterFleetsAsync(
        CombatBattleEntity battle,
        IReadOnlyList<CombatFleetEntity> fleets,
        BattleState? existing,
        CombatSettings settings,
        CancellationToken cancellationToken)
    {
        List<CombatSquadronEntity> squadrons = [];
        List<ShipState> ships = [];

        foreach (CombatFleetEntity fleet in fleets)
        {
            AppliedFormation applied = await _setup.ApplyFormationAsync(battle, fleet, null, cancellationToken).ConfigureAwait(false);
            IReadOnlyList<CombatSquadronEntity> made = applied.Squadrons;
            IReadOnlyList<ShipState> built = await _setup.BuildShipsAsync(made, cancellationToken).ConfigureAwait(false);
            SplitHoldResult split = await _setup.SplitHoldAsync(battle, fleet.FleetId, built, applied.Plan, cancellationToken).ConfigureAwait(false);

            squadrons.AddRange(made);
            ships.AddRange(BattleSetupService.WithHolds(built, split.Holds).Select(ship => ship with { HoldFree = split.Free.GetValueOrDefault(ship.ShipId) }));
        }

        Dictionary<long, DeploymentZone> zones = await _setup.ReadZonesAsync(battle.Id, cancellationToken).ConfigureAwait(false);
        Dictionary<long, DeploymentZone> entryZones = await _setup.ReadEntryZonesAsync(battle.Id, cancellationToken).ConfigureAwait(false);
        BattleLogic logic = await _setup.ReadLogicAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ShipState> placed = BattleSetupService.Place(ships, squadrons, zones, entryZones, settings);

        if (existing is null)
        {
            FieldState field = await _setup.ReadFieldAsync(battle.Id, cancellationToken).ConfigureAwait(false);
            List<CombatSideEntity> sides = await _dbContext.Sides.AsNoTracking()
                .Where(entry => entry.BattleId == battle.Id)
                .OrderBy(entry => entry.Id)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            BattleState start = new(
                battle.Id,
                battle.Cycle,
                unchecked((ulong)battle.Seed),
                field,
                [.. sides.Select(side => new SideState(checked((int)side.Id), side.Role == BattleRoles.Attacker))],
                [],
                placed,
                [],
                []);

            return BattleSetupService.Compose(start, squadrons, logic);
        }

        BattleState merged = existing with { Ships = [.. existing.Ships, .. placed] };
        List<CombatSquadronEntity> all = await _dbContext.Squadrons.AsNoTracking()
            .Where(entry => entry.BattleId == battle.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return BattleSetupService.Compose(merged, all, logic);
    }

    /// <summary>
    /// Starts a phase: it ends at the planned moment, unless every side is ready first.
    /// </summary>
    private async Task BeginPhaseAsync(CombatBattleEntity battle, string phase, int seconds, CancellationToken cancellationToken)
    {
        battle.Phase = phase;
        battle.PhaseEndsAt = _clock.GameNow.AddSeconds(seconds);
        battle.Version++;

        // The sides have to say they are ready again in every phase.
        List<CombatFleetEntity> fleets = await _dbContext.CombatFleets
            .Where(entry => entry.BattleId == battle.Id && entry.LeftCycle == null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (CombatFleetEntity fleet in fleets)
        {
            // The enemy of a training battle has nothing to say, so it never holds the phase back: the player alone decides when it ends.
            fleet.Ready = battle.IsTraining && TrainingKeeper.IsEnemy(fleet.PlayerId);
        }

        if (battle.IsTraining)
        {
            await _training.TouchAsync(battle.Id, cancellationToken).ConfigureAwait(false);
        }

        await _scheduler.ScheduleAsync(
            new ScheduledEventRequest(
                checked((int)battle.SectorId),
                PhaseEndEventType,
                battle.PhaseEndsAt,
                JsonSerializer.Serialize(new PhaseEndPayload(battle.Id, phase, battle.Cycle)),
                DedupeKey(battle.Id, phase, battle.Cycle)),
            cancellationToken).ConfigureAwait(false);

        await NotifyAsync(battle.Id, PhaseChangedEvent, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// The battle is over: the sides get their result, the consequences are staged, and every fleet leaves it.
    /// </summary>
    private async Task FinishAsync(
        CombatBattleEntity battle,
        BattleState finalState,
        BattleOutcome outcome,
        bool limitReached,
        CancellationToken cancellationToken)
    {
        battle.State = BattleStates.Finished;
        battle.Phase = BattlePhases.Finished;
        battle.FinishedAt = _clock.GameNow;
        battle.Version++;

        List<CombatSideEntity> sides = await _dbContext.Sides
            .Where(entry => entry.BattleId == battle.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        // The side that stays alone wins. When the limit of the cycles is reached with both sides on the
        // field the attacker leaves, and the defender wins.
        foreach (CombatSideEntity side in sides)
        {
            side.Winner = outcome.Kind == OutcomeKinds.SideWon && outcome.SideId == side.Id
                ? true
                : limitReached && outcome.Kind != OutcomeKinds.SideWon && side.Role == BattleRoles.Defender
                    ? true
                    : outcome.Kind == OutcomeKinds.Draw && !limitReached
                        ? null
                        : false;
        }

        List<CombatFleetEntity> fleets = await _dbContext.CombatFleets
            .Where(entry => entry.BattleId == battle.Id && entry.LeftCycle == null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (CombatFleetEntity fleet in fleets)
        {
            fleet.LeftCycle = battle.Cycle;
        }

        // The sides and the fleets are saved first: the consequences read who won and who stood on which side.
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        if (battle.IsTraining)
        {
            // A training battle changes nothing in the game: no fleet, no stock, no letter, no debris. Its end is a summary for the player.
            await _training.FinishAsync(battle, finalState, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            await _results.ApplyAsync(battle.Id, finalState, outcome, cancellationToken).ConfigureAwait(false);

            foreach (CombatFleetEntity fleet in fleets)
            {
                await _pause.ResumeAfterBattleAsync(fleet.FleetId, cancellationToken).ConfigureAwait(false);
            }
        }

        await NotifyAsync(battle.Id, FinishedEvent, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Locks the row of a battle for the rest of the transaction, so two commands or events of one battle wait on each other.
    /// </summary>
    /// <param name="battleId">The battle.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The battle, or <see langword="null"/> when it does not exist.</returns>
    public async Task<CombatBattleEntity?> LockAsync(long battleId, CancellationToken cancellationToken)
    {
        List<CombatBattleEntity> rows = await _dbContext.Battles
            .FromSql($"SELECT * FROM combat_battle WHERE id = {battleId} FOR UPDATE")
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return rows.Count == 0 ? null : rows[0];
    }

    private async Task NotifyAsync(long battleId, string type, CancellationToken cancellationToken)
    {
        List<string> players = await _dbContext.CombatFleets.AsNoTracking()
            .Where(entry => entry.BattleId == battleId)
            .Select(entry => entry.PlayerId)
            .Distinct()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        CombatBattleEntity? battle = await _dbContext.Battles.AsNoTracking()
            .SingleOrDefaultAsync(entry => entry.Id == battleId, cancellationToken)
            .ConfigureAwait(false);

        // The document names the battle, the phase and the cycle, and nothing about what a side does not see.
        string payload = JsonSerializer.Serialize(new { battle_id = battleId, phase = battle?.Phase, cycle = battle?.Cycle });

        await _notifier.NotifyAsync(players, type, payload, cancellationToken).ConfigureAwait(false);
    }
}

/// <summary>
/// What the event that ends a phase holds (task 00065).
/// </summary>
/// <param name="BattleId">The battle.</param>
/// <param name="Phase">The phase that ends.</param>
/// <param name="Cycle">The cycle the phase belongs to.</param>
public sealed record PhaseEndPayload(long BattleId, string Phase, int Cycle);
