using System.Text.Json;
using Aetheris.Combat.Api;
using Aetheris.Combat.Configuration;
using Aetheris.Combat.Data;
using Aetheris.Combat.Data.Entities;
using Aetheris.Core.Errors;
using Aetheris.Core.Scheduling;
using Aetheris.Core.Time;
using Aetheris.Fleet;
using Aetheris.Production;
using Aetheris.Production.Api;
using Microsoft.EntityFrameworkCore;
using FleetTrainingDesign = Aetheris.Fleet.Api.TrainingDesignDto;

namespace Aetheris.Combat.Services;

/// <summary>
/// The training battle of a player (task 00074): the setup he asks for becomes two fleets that exist only in a session, a battle is fought
/// with them by the cycles of every battle, and nothing of it reaches the game: no fleet, no stock, no letter, no debris, no repair.
/// </summary>
public sealed class TrainingService
{
    /// <summary>The type of the event that removes a session nobody touches.</summary>
    public const string ExpireEventType = "combat.training_expire";

    private readonly CombatDbContext _dbContext;
    private readonly CombatUnitOfWork _unitOfWork;
    private readonly IFleetModule _fleets;
    private readonly IProductionModule _production;
    private readonly BattleSetupService _setup;
    private readonly ICombatCycleService _cycles;
    private readonly IEventScheduler _scheduler;
    private readonly IGameClock _clock;

    /// <summary>
    /// Initializes a new instance of the <see cref="TrainingService"/> class.
    /// </summary>
    /// <param name="dbContext">The combat context.</param>
    /// <param name="unitOfWork">The transaction of the module.</param>
    /// <param name="fleets">The fleet module, which knows the projects of the player.</param>
    /// <param name="production">The catalog of the ships.</param>
    /// <param name="setup">The builder of the state of a battle, which holds the settings.</param>
    /// <param name="cycles">The life of a battle.</param>
    /// <param name="scheduler">The scheduler of the events.</param>
    /// <param name="clock">The game clock.</param>
    public TrainingService(
        CombatDbContext dbContext,
        CombatUnitOfWork unitOfWork,
        IFleetModule fleets,
        IProductionModule production,
        BattleSetupService setup,
        ICombatCycleService cycles,
        IEventScheduler scheduler,
        IGameClock clock)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(fleets);
        ArgumentNullException.ThrowIfNull(production);
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(cycles);
        ArgumentNullException.ThrowIfNull(scheduler);
        ArgumentNullException.ThrowIfNull(clock);

        _dbContext = dbContext;
        _unitOfWork = unitOfWork;
        _fleets = fleets;
        _production = production;
        _setup = setup;
        _cycles = cycles;
        _scheduler = scheduler;
        _clock = clock;
    }

    /// <summary>
    /// Reads what the screen of the training needs.
    /// </summary>
    /// <param name="playerId">The player.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The projects, the stock, the limits and the last session.</returns>
    public async Task<TrainingOverviewDto> GetAsync(string playerId, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(playerId);

        IReadOnlyList<FleetTrainingDesign> designs = await _fleets.GetTrainingDesignsAsync(playerId, cancellationToken).ConfigureAwait(false);
        ShipCatalogDto catalog = await _production.GetShipCatalogAsync(cancellationToken).ConfigureAwait(false);
        CombatTrainingSessionEntity? session = await _dbContext.TrainingSessions.AsNoTracking()
            .SingleOrDefaultAsync(entry => entry.PlayerId == playerId, cancellationToken)
            .ConfigureAwait(false);
        CombatSettings settings = _setup.Settings();

        return new TrainingOverviewDto(
            [
                .. designs.Select(design => new Api.TrainingDesignDto(
                    design.DesignId,
                    design.Name,
                    design.HullNameKey,
                    design.ClassNameKey,
                    design.HoldCapacity,
                    TrainingBuilder.AmmunitionOf(design, catalog),
                    TrainingBuilder.WeaponsOf(design, catalog))),
            ],
            [.. catalog.Ammunition.OrderBy(round => round.Id).Select(round => new TrainingPartDto(round.Id, round.NameKey, 0d))],
            [.. catalog.Hulls.Where(hull => hull.Drone is not null && !hull.IsArchived).OrderBy(hull => hull.Id).Select(hull => new TrainingPartDto(hull.Id, hull.NameKey, (double)hull.Weight))],
            settings.TrainingShipMax,
            settings.SquadronMax,
            session is null ? null : SessionOf(session));
    }

    /// <summary>
    /// Starts a training battle from a setup. The old session of the player is removed first.
    /// </summary>
    /// <param name="playerId">The player.</param>
    /// <param name="setup">What the player asks for.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The battle.</returns>
    public Task<long> StartAsync(string playerId, TrainingSetup setup, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(playerId);
        ArgumentNullException.ThrowIfNull(setup);

        return _unitOfWork.RunAsync(() => StartCoreAsync(playerId, setup, null, cancellationToken), cancellationToken);
    }

    /// <summary>
    /// Starts the same training battle again: the same setup and the same seed, so the enemy is the same.
    /// </summary>
    /// <param name="playerId">The player.</param>
    /// <param name="battleId">The battle of the session to repeat.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The new battle.</returns>
    public Task<long> RepeatAsync(string playerId, long battleId, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(playerId);

        return _unitOfWork.RunAsync(
            async () =>
            {
                CombatTrainingSessionEntity session = await OwnSessionAsync(playerId, battleId, cancellationToken).ConfigureAwait(false);
                TrainingSetup setup = JsonSerializer.Deserialize<TrainingSetup>(session.SetupJson, TrainingJson.Options)!;

                return await StartCoreAsync(playerId, setup, session.Seed, cancellationToken).ConfigureAwait(false);
            },
            cancellationToken);
    }

    /// <summary>
    /// Ends a training battle at once and removes everything of it.
    /// </summary>
    /// <param name="playerId">The player.</param>
    /// <param name="battleId">The battle of the session.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A task that completes when the session is gone.</returns>
    public Task AbortAsync(string playerId, long battleId, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(playerId);

        return _unitOfWork.RunAsync(
            async () =>
            {
                CombatTrainingSessionEntity session = await OwnSessionAsync(playerId, battleId, cancellationToken).ConfigureAwait(false);

                await DeleteAsync(session, cancellationToken).ConfigureAwait(false);

                return 0;
            },
            cancellationToken);
    }

    /// <summary>
    /// Removes a session that nobody touched, or plans the event again when the session was touched after it was planned.
    /// </summary>
    /// <param name="sessionId">The session.</param>
    /// <param name="dueAt">The moment the event was due: a session that was touched after it was planned ends later than this.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A task that completes when the session is removed or the event is planned again.</returns>
    public Task ExpireAsync(long sessionId, DateTimeOffset dueAt, CancellationToken cancellationToken)
    {
        return _unitOfWork.RunAsync(
            async () =>
            {
                CombatTrainingSessionEntity? session = await _dbContext.TrainingSessions
                    .SingleOrDefaultAsync(entry => entry.Id == sessionId, cancellationToken)
                    .ConfigureAwait(false);

                if (session is null)
                {
                    return 0;
                }

                if (session.ExpiresAt <= dueAt)
                {
                    await DeleteAsync(session, cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    await PlanExpiryAsync(session, cancellationToken).ConfigureAwait(false);
                }

                return 0;
            },
            cancellationToken);
    }

    private static TrainingSessionDto SessionOf(CombatTrainingSessionEntity session) =>
        new(
            session.BattleId,
            session.State,
            session.Seed,
            session.ExpiresAt,
            JsonSerializer.Deserialize<TrainingSetup>(session.SetupJson, TrainingJson.Options)!,
            session.SummaryJson is null ? null : JsonSerializer.Deserialize<TrainingSummary>(session.SummaryJson, TrainingJson.Options));

    private async Task<CombatTrainingSessionEntity> OwnSessionAsync(string playerId, long battleId, CancellationToken cancellationToken) =>
        await _dbContext.TrainingSessions
            .SingleOrDefaultAsync(entry => entry.BattleId == battleId && entry.PlayerId == playerId, cancellationToken)
            .ConfigureAwait(false)
        ?? throw new GameException(CombatErrorCodes.TrainingSessionUnknown, "The player has no such training battle.");

    private async Task<long> StartCoreAsync(string playerId, TrainingSetup requested, long? seed, CancellationToken cancellationToken)
    {
        TrainingInputs inputs = await InputsAsync(playerId, cancellationToken).ConfigureAwait(false);

        TrainingBuilder.Validate(requested, inputs);

        CombatTrainingSessionEntity? old = await _dbContext.TrainingSessions
            .SingleOrDefaultAsync(entry => entry.PlayerId == playerId, cancellationToken)
            .ConfigureAwait(false);

        if (old is not null)
        {
            await DeleteAsync(old, cancellationToken).ConfigureAwait(false);
        }

        DateTimeOffset now = _clock.GameNow;
        CombatSettings settings = _setup.Settings();
        long chosenSeed = seed ?? requested.Enemy.Seed ?? BattleSeed.Mix(Random.Shared.NextInt64(), now);
        TrainingSetup setup = requested with { Enemy = requested.Enemy with { Seed = chosenSeed } };
        CombatTrainingSessionEntity session = new()
        {
            PlayerId = playerId,
            State = TrainingStates.Active,
            Seed = chosenSeed,
            SetupJson = JsonSerializer.Serialize(setup, TrainingJson.Options),
            SnapshotJson = "{}",
            CreatedAt = now,
            ExpiresAt = now.AddSeconds(settings.TrainingTtlSeconds),
        };

        _dbContext.TrainingSessions.Add(session);
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        TrainingBuild build = TrainingBuilder.Build(session.Id, playerId, setup, chosenSeed, inputs);

        session.SnapshotJson = JsonSerializer.Serialize(build.Snapshot, TrainingJson.Options);

        CombatBattleEntity battle = new()
        {
            SectorId = TrainingIds.Sector,
            IsTraining = true,
            Seed = chosenSeed,
            State = BattleStates.Active,
            Cycle = 0,
            Phase = BattlePhases.Deploy,
            PhaseEndsAt = now,
            Version = 1,
            CreatedAt = now,
        };

        _dbContext.Battles.Add(battle);
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        // The player attacks from the west edge and the enemy defends the east one: a training battle has no approach.
        CombatSideEntity attacker = new() { BattleId = battle.Id, Role = BattleRoles.Attacker, ZoneJson = BattleFactory.Zone(BattleFactory.WestEdge, 0d, settings) };
        CombatSideEntity defender = new() { BattleId = battle.Id, Role = BattleRoles.Defender, ZoneJson = BattleFactory.Zone(BattleFactory.EastEdge, Math.PI, settings) };

        _dbContext.Sides.Add(attacker);
        _dbContext.Sides.Add(defender);
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        TrainingFleetData own = build.Snapshot.Fleets[0];
        TrainingFleetData enemy = build.Snapshot.Fleets[1];

        _dbContext.CombatFleets.Add(new CombatFleetEntity { BattleId = battle.Id, SideId = attacker.Id, FleetId = own.Fleet.FleetId, PlayerId = own.Fleet.PlayerId, EnteredCycle = 0 });
        _dbContext.CombatFleets.Add(new CombatFleetEntity { BattleId = battle.Id, SideId = defender.Id, FleetId = enemy.Fleet.FleetId, PlayerId = enemy.Fleet.PlayerId, EnteredCycle = 0 });

        // The player gives his own orders: his fleet has no rule to act for him. The enemy acts by its random scenario.
        _dbContext.Scenarios.Add(new CombatScenarioEntity { FleetId = own.Fleet.FleetId, UpdatedAt = now, Version = 1 });
        _dbContext.Scenarios.Add(new CombatScenarioEntity { FleetId = enemy.Fleet.FleetId, UpdatedAt = now, Version = 1 });
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        _dbContext.ScenarioRules.AddRange(
            build.EnemyRules.Select(rule => new CombatScenarioRuleEntity
            {
                FleetId = enemy.Fleet.FleetId,
                Position = checked((short)rule.Position),
                ConditionCode = rule.ConditionCode,
                Operator = rule.Operator,
                Value = rule.Value,
                ActionCode = rule.ActionCode,
                ActionParamsJson = rule.ActionParamsJson,
            }));
        session.BattleId = battle.Id;
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await PlanExpiryAsync(session, cancellationToken).ConfigureAwait(false);
        await _cycles.StartAsync(battle.Id, cancellationToken).ConfigureAwait(false);

        return battle.Id;
    }

    private async Task<TrainingInputs> InputsAsync(string playerId, CancellationToken cancellationToken)
    {
        IReadOnlyList<FleetTrainingDesign> designs = await _fleets.GetTrainingDesignsAsync(playerId, cancellationToken).ConfigureAwait(false);
        ShipCatalogDto catalog = await _production.GetShipCatalogAsync(cancellationToken).ConfigureAwait(false);
        List<string> behaviors = await _dbContext.Behaviors.AsNoTracking()
            .Where(row => !row.IsArchived)
            .OrderBy(row => row.SortOrder)
            .ThenBy(row => row.Id)
            .Select(row => row.Code)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        List<string> targetRules = await _dbContext.TargetRules.AsNoTracking()
            .Where(row => !row.IsArchived)
            .OrderBy(row => row.SortOrder)
            .ThenBy(row => row.Id)
            .Select(row => row.Code)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        List<ScenarioTemplateEntity> templates = await _dbContext.ScenarioTemplates.AsNoTracking()
            .Where(row => !row.IsArchived)
            .OrderBy(row => row.SortOrder)
            .ThenBy(row => row.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        int[] templateIds = [.. templates.Select(row => row.Id)];
        ILookup<int, ScenarioTemplateRuleEntity> rulesOfTemplate = (await _dbContext.ScenarioTemplateRules.AsNoTracking()
            .Where(row => templateIds.Contains(row.TemplateId))
            .OrderBy(row => row.Position)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false))
            .ToLookup(row => row.TemplateId);
        string cycleCondition = await _dbContext.ScenarioConditions.AsNoTracking()
            .Where(row => row.LogicCode == ScenarioConditionLogics.CycleNumber && !row.IsArchived)
            .Select(row => row.Code)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false) ?? string.Empty;
        string applyFormation = await _dbContext.ScenarioActions.AsNoTracking()
            .Where(row => row.LogicCode == ScenarioActionLogics.ApplyFormation && !row.IsArchived)
            .Select(row => row.Code)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false) ?? string.Empty;
        CombatSettings settings = _setup.Settings();

        if (behaviors.Count == 0 || targetRules.Count == 0)
        {
            throw new GameException(CombatErrorCodes.TrainingEmpty, "The references of the battles have no behavior or no rule of the targets.");
        }

        return new TrainingInputs(
            designs.ToDictionary(design => design.DesignId),
            catalog,
            behaviors,
            targetRules,
            [
                .. templates.Select(template => new TrainingTemplate(
                    template.Code,
                    [.. rulesOfTemplate[template.Id].Select(rule => new TrainingRuleRow(rule.Position, rule.ConditionCode, rule.Operator, rule.Value, rule.ActionCode, rule.ActionParamsJson))])),
            ],
            cycleCondition,
            applyFormation,
            settings.TrainingShipMax,
            settings.SquadronMax,
            Math.Min(settings.TrainingEnemyFormationMax, settings.FormationMax),
            settings.TrainingEnemyHoldShareMin);
    }

    private Task PlanExpiryAsync(CombatTrainingSessionEntity session, CancellationToken cancellationToken) =>
        _scheduler.ScheduleAsync(
            new ScheduledEventRequest(
                TrainingIds.Sector,
                ExpireEventType,
                session.ExpiresAt,
                JsonSerializer.Serialize(new TrainingExpirePayload(session.Id)),
                ExpiryKey(session.Id, session.ExpiresAt)),
            cancellationToken);

    /// <summary>
    /// The key an expiry event is planned under: the session and the moment, so the event that is running can plan the next one.
    /// </summary>
    /// <param name="sessionId">The session.</param>
    /// <param name="runAt">The moment the event is due.</param>
    /// <returns>The key.</returns>
    public static string ExpiryKey(long sessionId, DateTimeOffset runAt) =>
        $"{ExpireEventType}:{sessionId.ToString(System.Globalization.CultureInfo.InvariantCulture)}:{runAt.UtcTicks.ToString(System.Globalization.CultureInfo.InvariantCulture)}";

    /// <summary>
    /// Removes a session with its battle, its scenarios and its pending events: no row of the training is left anywhere.
    /// </summary>
    private async Task DeleteAsync(CombatTrainingSessionEntity session, CancellationToken cancellationToken)
    {
        if (session.BattleId is long battleId)
        {
            CombatBattleEntity? battle = await _dbContext.Battles.AsNoTracking()
                .SingleOrDefaultAsync(entry => entry.Id == battleId, cancellationToken)
                .ConfigureAwait(false);

            if (battle is not null)
            {
                await _scheduler.CancelPendingAsync(CombatCycleService.DedupeKey(battleId, battle.Phase, battle.Cycle), cancellationToken).ConfigureAwait(false);
            }

            long[] fleetIds =
            [
                TrainingIds.FleetId(session.Id, TrainingIds.PlayerFleetSlot),
                TrainingIds.FleetId(session.Id, TrainingIds.EnemyFleetSlot),
            ];

            await _dbContext.Orders.Where(entry => entry.BattleId == battleId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
            await _dbContext.Segments.Where(entry => entry.BattleId == battleId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
            await _dbContext.States.Where(entry => entry.BattleId == battleId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
            await _dbContext.ShipHolds.Where(entry => entry.BattleId == battleId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
            await _dbContext.FieldObjects.Where(entry => entry.BattleId == battleId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
            await _dbContext.Squadrons.Where(entry => entry.BattleId == battleId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
            await _dbContext.CombatFleets.Where(entry => entry.BattleId == battleId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
            await _dbContext.Sides.Where(entry => entry.BattleId == battleId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
            await _dbContext.Scenarios.Where(entry => fleetIds.Contains(entry.FleetId)).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
            await _dbContext.Battles.Where(entry => entry.Id == battleId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        }

        await _scheduler.CancelPendingContainingAsync(ExpireEventType, JsonSerializer.Serialize(new TrainingExpirePayload(session.Id)), cancellationToken).ConfigureAwait(false);
        _dbContext.TrainingSessions.Remove(session);
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}

/// <summary>
/// What the event that removes a session names.
/// </summary>
/// <param name="SessionId">The session.</param>
public sealed record TrainingExpirePayload(long SessionId);
