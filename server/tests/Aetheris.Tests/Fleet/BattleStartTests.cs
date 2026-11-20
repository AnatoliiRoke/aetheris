using System.Net;
using System.Reflection;
using System.Text.Json;
using Aetheris.Combat.Configuration;
using Aetheris.Combat.Data;
using Aetheris.Combat.Data.Entities;
using Aetheris.Combat.Services;
using Aetheris.Core.Configuration;
using Aetheris.Core.Data;
using Aetheris.Core.Scheduling;
using Aetheris.Core.Time;
using Aetheris.Fleet;
using Aetheris.Fleet.Abstractions;
using Aetheris.Fleet.Api;
using Aetheris.Fleet.Configuration;
using Aetheris.Fleet.Data;
using Aetheris.Fleet.Data.Entities;
using Aetheris.Fleet.Services;
using Aetheris.Host.Data;
using Aetheris.Host.Data.Entities;
using Aetheris.Host.Observability;
using Aetheris.Host.Scheduling;
using Aetheris.Production;
using Aetheris.Production.Configuration;
using Aetheris.Tests.Infrastructure;
using Aetheris.Tests.Planets;
using Aetheris.World;
using Aetheris.World.Api;
using Aetheris.World.Configuration;
using Aetheris.World.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Aetheris.Tests.Fleet;

/// <summary>
/// How a battle starts (task 00064): an attack that cannot be given, the protection of a new player,
/// a peaceful meeting, the intercept stance on the ground and in flight, one battle with the bodies
/// of the place, a second attack that joins it, and a course that is counted again.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed partial class BattleStartTests : IAsyncLifetime
{
    private const string Spaceport = "building_6";
    private const string HullCode = "part_h_21";
    private const string DriveCode = "part_m_1";
    private const string RadarCode = "part_m_59";
    private const string ReactorCode = "part_m_7";
    private const string Fleets = "/api/v1/fleet/fleets";
    private const string Plans = "/api/v1/fleet/flight-plans";
    private const string Execute = "/api/v1/fleet/flight-plans/execute";
    private const int CrewSize = 7;
    private const int IntactCondition = 100;
    private const int NameMarkLength = 6;
    private const int PursuerDriveCount = 2;
    private const long WaitSeconds = 86_400;
    private const double CloseSeparation = 40d;
    private const double FarSeparation = 150d;
    private const double PursuitSeparation = 30d;
    private const double ApproachAxis = 1d;
    private const int ContactWindowSeconds = 2;
    private const int ShipsAdded = 20;
    private const double SeparatedBattleOffset = 1_000_000d;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private readonly AetherisTestFactory _factory;

    private DriveConsumptionScope? _consumption;

    /// <summary>
    /// Initializes a new instance of the <see cref="BattleStartTests"/> class.
    /// </summary>
    /// <param name="factory">The factory of the tests.</param>
    public BattleStartTests(AetherisTestFactory factory)
    {
        _factory = factory;
    }

    /// <summary>Prepares a test of the class.</summary>
    /// <returns>A task that completes at once.</returns>
    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    /// <summary>Puts the consumption of the drives back after the test.</summary>
    /// <returns>A task that completes when the drives are put back.</returns>
    public async ValueTask DisposeAsync()
    {
        if (_consumption is not null)
        {
            await _consumption.DisposeAsync();
        }
    }

    /// <summary>An attack on a fleet the player cannot see is refused when the plan is written.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task An_attack_on_an_invisible_fleet_is_refused()
    {
        await ResetAsync();
        using PlanetsTestPlayer attacker = await FoundAsync();
        using PlanetsTestPlayer defender = await FoundAsync();
        Ship attackerShip = await FleetAsync(attacker, (DriveCode, 1));
        Ship defenderShip = await FleetAsync(defender, (DriveCode, 1));
        await ParkAsync(defenderShip.FleetId, await HomeAsync(defender), 0d);

        Assert.Contains(
            FleetErrorCodes.AttackTargetNotVisible,
            await RefusalAsync(attacker, Plans, AttackPlan(attackerShip.FleetId, defenderShip, false)));
    }

    /// <summary>A new player cannot be attacked while the protection lasts.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task A_new_player_is_protected_from_an_attack()
    {
        await ResetAsync();
        await RevealMapAsync();
        using PlanetsTestPlayer attacker = await FoundAsync();
        using PlanetsTestPlayer defender = await FoundAsync();
        Ship attackerShip = await FleetAsync(attacker, (DriveCode, 1));
        Ship defenderShip = await FleetAsync(defender, (DriveCode, 1));

        Assert.Contains(
            FleetErrorCodes.AttackProtectedNewbie,
            await RefusalAsync(attacker, Plans, AttackPlan(attackerShip.FleetId, defenderShip, false)));
    }

    /// <summary>Two fleets that meet without an attack and without the stance do not open a battle.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task A_peaceful_meeting_opens_no_battle()
    {
        await ResetAsync();
        await AllowAttacksAsync();
        using PlanetsTestPlayer leftPlayer = await FoundAsync();
        using PlanetsTestPlayer rightPlayer = await FoundAsync();
        Ship left = await FleetAsync(leftPlayer, (DriveCode, 1));
        Ship right = await FleetAsync(rightPlayer, (DriveCode, 1));
        WorldPlaceDto home = await HomeAsync(leftPlayer);
        await ParkAsync(left.FleetId, home, 0d);
        await ParkAsync(right.FleetId, home, PursuitSeparation);
        (double localX, double localY, double localZ) = await LocalAsync(home);

        await CommandAsync(leftPlayer, Plans, FlyPlan(left.FleetId, home.SectorId, localX, localY, localZ, false));
        await CommandAsync(leftPlayer, Execute, new { fleet_id = left.FleetId });
        await CommandAsync(rightPlayer, Plans, FlyPlan(right.FleetId, home.SectorId, localX, localY, localZ, false));
        await CommandAsync(rightPlayer, Execute, new { fleet_id = right.FleetId });
        await RunUntilAsync((await FlightAsync(right.FleetId)).ArrivesAt);

        Assert.Empty(await CombatFleetsAsync(left.FleetId, right.FleetId));
        Assert.Empty(await PendingAsync(InterceptService.CheckEventType));
    }

    /// <summary>A fleet that stands with the stance opens a battle when an enemy is already in range.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task A_stationed_intercept_opens_a_battle_inline()
    {
        await ResetAsync();
        await AllowAttacksAsync();
        using PlanetsTestPlayer hunterPlayer = await FoundAsync();
        using PlanetsTestPlayer quarryPlayer = await FoundAsync();
        Ship hunter = await FleetAsync(hunterPlayer, (DriveCode, 1), (RadarCode, 1));
        Ship quarry = await FleetAsync(quarryPlayer, (DriveCode, 1));
        WorldPlaceDto home = await HomeAsync(hunterPlayer);
        await ParkAsync(hunter.FleetId, home, 0d);
        await ParkAsync(quarry.FleetId, home, CloseSeparation);
        (double localX, double localY, double localZ) = await LocalAsync(home);

        await CommandAsync(hunterPlayer, Plans, WaitPlan(hunter.FleetId, true));
        await CommandAsync(hunterPlayer, Execute, new { fleet_id = hunter.FleetId });
        await CommandAsync(quarryPlayer, Plans, FlyPlan(quarry.FleetId, home.SectorId, localX, localY, localZ, false));
        await CommandAsync(quarryPlayer, Execute, new { fleet_id = quarry.FleetId });

        Assert.Equal(FleetStates.InCombat, (await FleetRowAsync(hunter.FleetId)).StateCode);
        Assert.Equal(FleetStates.InCombat, (await FleetRowAsync(quarry.FleetId)).StateCode);
        Assert.Equal(FlightPlanStates.PausedByCombat, (await PlanAsync(hunter.FleetId)).StateCode);
        Assert.Single((await CombatFleetsAsync(hunter.FleetId, quarry.FleetId)).Select(link => link.BattleId).Distinct());
    }

    /// <summary>A fleet that flies with the stance opens a battle at the closest approach.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task A_flying_intercept_opens_a_battle_at_the_closest_approach()
    {
        await ResetAsync();
        await AllowAttacksAsync();
        using PlanetsTestPlayer hunterPlayer = await FoundAsync();
        using PlanetsTestPlayer quarryPlayer = await FoundAsync();
        Ship hunter = await FleetAsync(hunterPlayer, (DriveCode, 1), (RadarCode, 1));
        Ship quarry = await FleetAsync(quarryPlayer, (DriveCode, 1));
        WorldPlaceDto home = await HomeAsync(quarryPlayer);
        long quarryObjectId = await PlanetObjectIdAsync(quarryPlayer.PlanetId);
        await ParkAsync(quarry.FleetId, home, 0d);
        await ParkAsync(hunter.FleetId, home, FarSeparation);

        await CommandAsync(hunterPlayer, Plans, PlanetFlyPlan(hunter.FleetId, quarryObjectId, true));
        await CommandAsync(hunterPlayer, Execute, new { fleet_id = hunter.FleetId });

        Assert.Empty(await CombatFleetsAsync(hunter.FleetId, quarry.FleetId));
        Assert.NotEmpty(await PendingAsync(InterceptService.CheckEventType));

        await RunUntilAsync((await FlightAsync(hunter.FleetId)).ArrivesAt);

        Assert.Equal(FleetStates.InCombat, (await FleetRowAsync(hunter.FleetId)).StateCode);
        Assert.Equal(FleetStates.InCombat, (await FleetRowAsync(quarry.FleetId)).StateCode);
        Assert.Single((await CombatFleetsAsync(hunter.FleetId, quarry.FleetId)).Select(link => link.BattleId).Distinct());
    }

    /// <summary>
    /// An attack opens one battle, pauses both plans, copies the home body, and a repeated meeting
    /// does not open a second battle. A later attack on the same fleet joins that battle.
    /// </summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task An_attack_opens_one_battle_and_the_next_attack_joins_it()
    {
        await ResetAsync();
        await AllowAttacksAsync();
        using PlanetsTestPlayer attackerPlayer = await FoundAsync();
        using PlanetsTestPlayer defenderPlayer = await FoundAsync();
        using PlanetsTestPlayer reinforcementPlayer = await FoundAsync();
        Ship attacker = await FleetAsync(attackerPlayer, (DriveCode, 1));
        Ship defender = await FleetAsync(defenderPlayer, (DriveCode, 1));
        Ship reinforcement = await FleetAsync(reinforcementPlayer, (DriveCode, 1));
        WorldPlaceDto home = await HomeAsync(attackerPlayer);
        long homeObjectId = await PlanetObjectIdAsync(attackerPlayer.PlanetId);
        await ParkAsync(attacker.FleetId, home, 0d);
        await ParkAsync(defender.FleetId, home, 0d);
        await ParkAsync(reinforcement.FleetId, home, 0d);
        await CommandAsync(defenderPlayer, Plans, WaitPlan(defender.FleetId, false));

        await CommandAsync(attackerPlayer, Plans, AttackPlan(attacker.FleetId, defender, false));
        await CommandAsync(attackerPlayer, Execute, new { fleet_id = attacker.FleetId });
        ScheduledEventEntity contact = (await PendingAsync(AttackOrderService.ContactEventType)).Single();

        Assert.Equal(AttackOrderService.ContactDedupe(attacker.FleetId, defender.FleetId), contact.DedupeKey);

        await RunUntilAsync(_factory.Services.GetRequiredService<IGameClock>().GameNow.AddSeconds(ContactWindowSeconds));

        List<CombatFleetEntity> opened = await CombatFleetsAsync(attacker.FleetId, defender.FleetId);
        long battleId = Assert.Single(opened.Select(link => link.BattleId).Distinct());
        CombatBattleEntity battle = await BattleAsync(battleId);

        Assert.Equal(FleetStates.InCombat, (await FleetRowAsync(attacker.FleetId)).StateCode);
        Assert.Equal(FleetStates.InCombat, (await FleetRowAsync(defender.FleetId)).StateCode);
        Assert.Equal(FlightPlanStates.PausedByCombat, (await PlanAsync(attacker.FleetId)).StateCode);
        Assert.Equal(FlightPlanStates.PausedByCombat, (await PlanAsync(defender.FleetId)).StateCode);
        Assert.Equal(battle.Cycle, opened.Single(link => link.FleetId == attacker.FleetId).EnteredCycle);
        Assert.Equal(battle.Cycle, opened.Single(link => link.FleetId == defender.FleetId).EnteredCycle);
        Assert.Contains(
            await FieldObjectsAsync(battleId),
            copied => copied.Kind == Aetheris.Combat.Engine.FieldObjectKinds.Planet && copied.BodyRef == homeObjectId);

        int battleCount = await BattleCountAsync();

        await ReplayContactAsync(attacker.FleetId, defender.FleetId, home);

        Assert.Equal(battleCount, await BattleCountAsync());

        await CommandAsync(reinforcementPlayer, Plans, AttackPlan(reinforcement.FleetId, defender, false));
        await CommandAsync(reinforcementPlayer, Execute, new { fleet_id = reinforcement.FleetId });
        await RunUntilAsync(_factory.Services.GetRequiredService<IGameClock>().GameNow.AddSeconds(ContactWindowSeconds));

        List<CombatFleetEntity> joined = await CombatFleetsAsync(attacker.FleetId, defender.FleetId, reinforcement.FleetId);

        Assert.Equal(battleCount, await BattleCountAsync());
        Assert.Equal(battleId, joined.Single(link => link.FleetId == reinforcement.FleetId).BattleId);
        Assert.Equal(battle.Cycle + 1, joined.Single(link => link.FleetId == reinforcement.FleetId).EnteredCycle);
    }

    /// <summary>A change of the target's course moves the meeting, and one meeting stays pending.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task A_changed_course_recomputes_the_meeting()
    {
        await ResetAsync();
        await AllowAttacksAsync();
        using PlanetsTestPlayer attackerPlayer = await FoundAsync();
        using PlanetsTestPlayer defenderPlayer = await FoundAsync();
        Ship attacker = await FleetAsync(attackerPlayer, (DriveCode, PursuerDriveCount));
        Ship defender = await FleetAsync(defenderPlayer, (DriveCode, 1));
        WorldPlaceDto home = await HomeAsync(attackerPlayer);
        long homeObjectId = await PlanetObjectIdAsync(attackerPlayer.PlanetId);
        await ParkAsync(attacker.FleetId, home, 0d);
        await ParkAsync(defender.FleetId, home, PursuitSeparation);

        await CommandAsync(attackerPlayer, Plans, AttackPlan(attacker.FleetId, defender, false));
        await CommandAsync(attackerPlayer, Execute, new { fleet_id = attacker.FleetId });
        DateTimeOffset firstArrival = (await FlightAsync(attacker.FleetId)).ArrivesAt;
        DateTimeOffset firstContact = (await PendingAsync(AttackOrderService.ContactEventType)).Single().RunAt;

        await CommandAsync(defenderPlayer, Plans, PlanetFlyPlan(defender.FleetId, homeObjectId, false));
        await CommandAsync(defenderPlayer, Execute, new { fleet_id = defender.FleetId });

        Assert.Equal(firstContact, (await PendingAsync(AttackOrderService.ContactEventType)).Single().RunAt);

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            IGameClock clock = scope.ServiceProvider.GetRequiredService<IGameClock>();
            IScheduledEventHandler handler = Handler(scope.ServiceProvider, PursuitService.PlanChangedEventType);

            await handler.HandleAsync(
                new ScheduledEvent(
                    0,
                    home.SectorId,
                    PursuitService.PlanChangedEventType,
                    clock.GameNow,
                    JsonSerializer.Serialize(new PlanChangedPayload(defender.FleetId))),
                Token);
        }

        ScheduledEventEntity recomputed = (await PendingAsync(AttackOrderService.ContactEventType)).Single();

        Assert.Equal(AttackOrderService.ContactDedupe(attacker.FleetId, defender.FleetId), recomputed.DedupeKey);
        Assert.NotEqual(firstContact, recomputed.RunAt);
        Assert.NotEqual(firstArrival, (await FlightAsync(attacker.FleetId)).ArrivesAt);
        Assert.Equal(FlightPlanStates.Active, (await PlanAsync(attacker.FleetId)).StateCode);
        Assert.Equal(FleetStates.Flying, (await FleetRowAsync(attacker.FleetId)).StateCode);
    }

    /// <summary>
    /// Opening a battle reads the bodies of the place once, and the copied objects are those bodies.
    /// </summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task Opening_a_battle_reads_the_bodies_once()
    {
        await ResetAsync();
        using PlanetsTestPlayer attackerPlayer = await FoundAsync();
        using PlanetsTestPlayer defenderPlayer = await FoundAsync();
        Ship attacker = await FleetAsync(attackerPlayer, (DriveCode, 1));
        Ship defender = await FleetAsync(defenderPlayer, (DriveCode, 1));
        WorldPlaceDto home = await HomeAsync(attackerPlayer);
        await ParkAsync(attacker.FleetId, home, 0d);
        await ParkAsync(defender.FleetId, home, 0d);
        await CommandAsync(attackerPlayer, Plans, WaitPlan(attacker.FleetId, false));
        await CommandAsync(defenderPlayer, Plans, WaitPlan(defender.FleetId, false));

        long battleId;
        int bodyCalls;

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            IServiceProvider services = scope.ServiceProvider;
            IWorldModule world = services.GetRequiredService<IWorldModule>();
            BodyCallCounter counter = BodyCallCounter.Wrap(world);
            BattleFactory battles = new(
                services.GetRequiredService<CombatDbContext>(),
                services.GetRequiredService<IFleetModule>(),
                services.GetRequiredService<CombatUnitOfWork>(),
                counter.Proxy,
                services.GetRequiredService<IGameConfig>(),
                services.GetRequiredService<IGameClock>(),
                services.GetRequiredService<IEngagementPause>(),
                services.GetRequiredService<ICombatCycleService>());

            battleId = await battles.CreateAsync(
                new CreateBattleRequest(
                    attacker.FleetId,
                    defender.FleetId,
                    home.X,
                    home.Y,
                    home.Z,
                    home.SectorId,
                    ApproachAxis,
                    0d,
                    0d),
                Token);
            bodyCalls = counter.Calls;
        }

        CombatSettings settings = CombatSettings.FromConfig(_factory.Services.GetRequiredService<IGameConfig>());
        double radius = Math.Max(settings.FieldWidth, settings.FieldHeight);
        IReadOnlyList<WorldBodyInRangeDto> bodies;

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            bodies = await scope.ServiceProvider.GetRequiredService<IWorldModule>()
                .GetBodiesAndFieldsAsync(home.SectorId, home.X, home.Y, home.Z, radius, Token);
        }

        List<CombatFieldObjectEntity> copied = await FieldObjectsAsync(battleId);

        Assert.Equal(1, bodyCalls);
        Assert.NotEmpty(bodies);
        Assert.Equal(bodies.Count, copied.Count);
        Assert.Equal(FlightPlanStates.PausedByCombat, (await PlanAsync(attacker.FleetId)).StateCode);
        Assert.Equal(FlightPlanStates.PausedByCombat, (await PlanAsync(defender.FleetId)).StateCode);
    }

    /// <summary>
    /// Opening a battle sends the same number of commands to the database whatever the number of
    /// the ships of the fleets: the fleets and their ships are read in two queries, not one per ship.
    /// </summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task Opening_a_battle_costs_the_same_queries_for_any_number_of_ships()
    {
        await ResetAsync();
        using PlanetsTestPlayer firstAttackerPlayer = await FoundAsync();
        using PlanetsTestPlayer firstDefenderPlayer = await FoundAsync();
        using PlanetsTestPlayer secondAttackerPlayer = await FoundAsync();
        using PlanetsTestPlayer secondDefenderPlayer = await FoundAsync();
        Ship firstAttacker = await FleetAsync(firstAttackerPlayer, (DriveCode, 1));
        Ship firstDefender = await FleetAsync(firstDefenderPlayer, (DriveCode, 1));
        Ship secondAttacker = await FleetAsync(secondAttackerPlayer, (DriveCode, 1));
        Ship secondDefender = await FleetAsync(secondDefenderPlayer, (DriveCode, 1));
        WorldPlaceDto home = await HomeAsync(firstAttackerPlayer);

        // The second pair stands far from the first, outside the radius where a fleet joins a
        // battle, so each pair opens its own battle and the two counts are of the same work.
        foreach (Ship ship in new[] { firstAttacker, firstDefender })
        {
            await ParkAsync(ship.FleetId, home, 0d);
        }

        foreach (Ship ship in new[] { secondAttacker, secondDefender })
        {
            await ParkAsync(ship.FleetId, home, SeparatedBattleOffset);
        }

        await AddShipsAsync(secondAttacker, ShipsAdded);
        await AddShipsAsync(secondDefender, ShipsAdded);

        // The ships were put into the table behind the back of the formations; the first read of a fleet puts them
        // in step, once, so the count below is the cost of the battle and not of that repair.
        using (IServiceScope warm = _factory.Services.CreateScope())
        {
            IFleetModule fleets = warm.ServiceProvider.GetRequiredService<IFleetModule>();

            foreach (Ship ship in new[] { secondAttacker, secondDefender })
            {
                await fleets.GetBattleFormationsAsync(ship.FleetId, Token);
            }
        }

        WorldPlaceDto separated = home with { X = home.X + SeparatedBattleOffset };
        int fewShips = await CommandsOfBattleAsync(firstAttacker, firstDefender, home);
        int manyShips = await CommandsOfBattleAsync(secondAttacker, secondDefender, separated);

        Assert.True(fewShips > 0);
        Assert.Equal(fewShips, manyShips);
    }

    /// <summary>
    /// The fleet contract reads the owner and the ships of a fleet and the stacks of a ship from the
    /// database, and the battle builds a state from them; an identifier that does not exist is
    /// skipped (tasks 00063 and 00064).
    /// </summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task The_fleet_contract_reads_the_ships_for_a_battle_from_the_database()
    {
        await ResetAsync();
        using PlanetsTestPlayer player = await FoundAsync();
        Ship ship = await FleetAsync(player, (DriveCode, 1));
        await AddShipsAsync(ship, 2);

        using IServiceScope scope = _factory.Services.CreateScope();
        IServiceProvider services = scope.ServiceProvider;
        IFleetModule fleets = services.GetRequiredService<IFleetModule>();
        IReadOnlyList<BattleFleetDto> read = await fleets.GetBattleFleetsAsync([ship.FleetId, long.MaxValue], Token);

        BattleFleetDto fleet = Assert.Single(read);
        Assert.Equal(ship.FleetId, fleet.FleetId);
        Assert.Equal(player.Account.UserId, fleet.PlayerId);
        Assert.Equal(3, fleet.ShipIds.Count);
        Assert.Equal(ship.ShipId, fleet.ShipIds[0]);

        IReadOnlyList<BattleShipDto> ships = await fleets.GetBattleShipsAsync([.. fleet.ShipIds, long.MaxValue], Token);

        Assert.Equal(3, ships.Count);
        BattleShipDto first = ships.Single(entry => entry.ShipId == ship.ShipId);
        Assert.Equal(2, first.Modules.Count);
        Assert.Single(first.Modules, module => module.IsHull);

        BattleShipModuleDto drive = first.Modules.Single(module => !module.IsHull);
        Assert.Equal(1, drive.Quantity);
        Assert.NotNull(drive.SlotPriority);

        ShipStateBuilder builder = new(services.GetRequiredService<ICombatFleets>(), services.GetRequiredService<IProductionModule>(), services.GetRequiredService<Aetheris.World.IWorldModule>());
        IReadOnlyList<Aetheris.Combat.Engine.ShipState> states = await builder.BuildAsync([ship.ShipId, long.MaxValue], Token);

        Aetheris.Combat.Engine.ShipState state = Assert.Single(states);
        Assert.Equal(ship.ShipId, state.ShipId);
        Assert.True(state.Hull > 0);
        Assert.NotEmpty(state.Modules);
    }

    private async Task<int> CommandsOfBattleAsync(Ship attacker, Ship defender, WorldPlaceDto home)
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        BattleFactory battles = scope.ServiceProvider.GetRequiredService<BattleFactory>();
        RequestTrace trace = new(Guid.NewGuid().ToString("N"));

        using (trace.Begin())
        {
            await battles.CreateAsync(
                new CreateBattleRequest(
                    attacker.FleetId,
                    defender.FleetId,
                    home.X,
                    home.Y,
                    home.Z,
                    home.SectorId,
                    ApproachAxis,
                    0d,
                    0d),
                Token);
        }

        return trace.Commands;
    }

    private async Task AddShipsAsync(Ship fleetShip, int count)
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        FleetDbContext database = scope.ServiceProvider.GetRequiredService<FleetDbContext>();
        ShipEntity template = await database.Ships.AsNoTracking().SingleAsync(ship => ship.Id == fleetShip.ShipId, Token);
        List<ShipModuleEntity> templateModules = await database.ShipModules.AsNoTracking().Where(module => module.ShipId == fleetShip.ShipId).ToListAsync(Token);
        int position = await database.FleetShips.CountAsync(entry => entry.FleetId == fleetShip.FleetId, Token);
        DateTimeOffset now = DateTimeOffset.UtcNow;

        for (int i = 0; i < count; i++)
        {
            ShipEntity extra = new()
            {
                PlayerId = template.PlayerId,
                PlanetId = template.PlanetId,
                ShipDesignId = template.ShipDesignId,
                Crew = template.Crew,
                StateCode = ShipStates.Ready,
                CreatedAt = now,
                ModuleIds =
                [
                    .. templateModules.Select(module => new ShipModuleEntity
                    {
                        PartTypeId = module.PartTypeId,
                        MarkLevel = module.MarkLevel,
                        ConditionPercent = module.ConditionPercent,
                        ConditionCode = module.ConditionCode,
                        Quantity = module.Quantity,
                        IsHull = module.IsHull,
                    }),
                ],
            };
            database.Ships.Add(extra);
            await database.SaveChangesAsync(Token);
            database.FleetShips.Add(new FleetShipEntity { FleetId = fleetShip.FleetId, ShipId = extra.Id, Position = ++position });
        }

        await database.SaveChangesAsync(Token);
    }

    private async Task ResetAsync()
    {
        await PlanetsTestData.ResetAsync(_factory);

        using IServiceScope scope = _factory.Services.CreateScope();
        IServiceProvider services = scope.ServiceProvider;
        await AetherisTestFactory.SetParameterAsync(services, ProductionConfigKeys.CatalogCacheSeconds, "0");
        await AetherisTestFactory.SetParameterAsync(services, FleetConfigKeys.FleetNameMaxLength, "64");
        await AetherisTestFactory.SetParameterAsync(services, FleetConfigKeys.FlightPlanMaxOrders, "32");
        await AetherisTestFactory.SetParameterAsync(services, FleetConfigKeys.ExtractionCycleSeconds, "900");
        await services.GetRequiredService<IProductionModule>().EnsureAsync(Token);
        await services.GetRequiredService<IFleetModule>().EnsureAsync(Token);

        if (_consumption is null)
        {
            _consumption = await DriveConsumptionScope.SetAsync(_factory.Services, 0m, Token);
        }
        else
        {
            await _consumption.ApplyAsync(Token);
        }
    }

    private async Task RevealMapAsync()
    {
        using IServiceScope scope = _factory.Services.CreateScope();

        await AetherisTestFactory.SetParameterAsync(scope.ServiceProvider, WorldConfigKeys.RevealAll, "true");
    }

    private async Task AllowAttacksAsync()
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        IServiceProvider services = scope.ServiceProvider;

        await AetherisTestFactory.SetParameterAsync(services, WorldConfigKeys.RevealAll, "true");
        await AetherisTestFactory.SetParameterAsync(services, DefaultAttackRules.NewbieProtectionHoursKey, "0");
    }

    private async Task<PlanetsTestPlayer> FoundAsync()
    {
        PlanetsTestPlayer player = await PlanetsTestData.FoundAsync(_factory);

        using IServiceScope scope = _factory.Services.CreateScope();
        await PlanetsTestData.SetLevelAsync(scope.ServiceProvider, player.PlanetId, Spaceport, 1);

        return player;
    }

    private Task<Ship> FleetAsync(PlanetsTestPlayer player, params (string Code, int Count)[] modules) =>
        FleetOfHullAsync(player, HullCode, null, 0, modules);

    private async Task<Ship> FleetOfHullAsync(
        PlanetsTestPlayer player,
        string hullCode,
        string? droneCode,
        long droneCount,
        (string Code, int Count)[] modules)
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        string[] codes = [hullCode, .. modules.Select(module => module.Code), .. (droneCode is null ? [] : new[] { droneCode })];
        IReadOnlyDictionary<string, int> partIds = await scope.ServiceProvider
            .GetRequiredService<IProductionModule>()
            .FindPartIdsByFileCodeAsync(codes, Token);
        FleetDbContext database = scope.ServiceProvider.GetRequiredService<FleetDbContext>();
        DateTimeOffset now = DateTimeOffset.UtcNow;

        ShipDesignEntity design = new()
        {
            OwnerPlayerId = player.Account.UserId,
            PlanetId = player.PlanetId,
            Name = "Проєкт " + Guid.NewGuid().ToString("N")[..NameMarkLength],
            HullPartTypeId = partIds[hullCode],
            CreatedAt = now,
            UpdatedAt = now,
        };
        database.ShipDesigns.Add(design);
        await database.SaveChangesAsync(Token);

        int slotIndex = 0;

        foreach ((string code, int count) in modules)
        {
            for (int i = 0; i < count; i++)
            {
                database.ShipDesignSlots.Add(new ShipDesignSlotEntity
                {
                    DesignId = design.Id,
                    SlotIndex = slotIndex++,
                    PartTypeId = partIds[code],
                    MarkLevel = 1,
                });
            }
        }

        List<ShipModuleEntity> parts =
        [
            new ShipModuleEntity
            {
                PartTypeId = partIds[hullCode],
                MarkLevel = 1,
                ConditionPercent = IntactCondition,
                Quantity = 1,
                IsHull = true,
            },
        ];
        parts.AddRange(modules.Select(module => new ShipModuleEntity
        {
            PartTypeId = partIds[module.Code],
            MarkLevel = 1,
            ConditionPercent = IntactCondition,
            ConditionCode = ShipModuleConditions.Intact,
            Quantity = module.Count,
        }));

        ShipEntity ship = new()
        {
            PlayerId = player.Account.UserId,
            PlanetId = player.PlanetId,
            ShipDesignId = design.Id,
            Crew = CrewSize,
            StateCode = ShipStates.Ready,
            CreatedAt = now,
            ModuleIds = parts,
        };
        database.Ships.Add(ship);
        await database.SaveChangesAsync(Token);

        if (droneCode is not null && droneCount > 0)
        {
            database.ShipPartCargos.Add(new ShipPartCargoEntity { ShipId = ship.Id, PartTypeId = partIds[droneCode], MarkLevel = 1, Quantity = droneCount, UpdatedAt = now });
            await database.SaveChangesAsync(Token);
        }

        JsonElement view = await CommandAsync(player, Fleets, new { planet_id = player.PlanetId, name = "Флот", ship_ids = new[] { ship.Id } });
        long fleetId = view.GetProperty("fleets").EnumerateArray().Single().GetProperty("id").GetInt64();

        return new Ship(fleetId, ship.Id, player);
    }

    private async Task ParkAsync(long fleetId, WorldPlaceDto anchor, double offsetX)
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        FleetDbContext database = scope.ServiceProvider.GetRequiredService<FleetDbContext>();
        FleetEntity fleet = await database.Fleets.SingleAsync(entry => entry.Id == fleetId, Token);

        fleet.SectorId = anchor.SectorId;
        fleet.SystemId = anchor.SystemId;
        fleet.ObjectId = null;
        fleet.Orbit = null;
        fleet.PlanetId = 0;
        fleet.PositionX = anchor.X + offsetX;
        fleet.PositionY = anchor.Y;
        fleet.PositionZ = anchor.Z;
        fleet.StateCode = FleetStates.Stationed;
        await database.SaveChangesAsync(Token);
    }

    private async Task<WorldPlaceDto> HomeAsync(PlanetsTestPlayer player)
    {
        using IServiceScope scope = _factory.Services.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<IWorldModule>().GetPlanetPlaceAsync(player.PlanetId, Token)
            ?? throw new InvalidOperationException("The body has no place.");
    }

    private async Task<long> PlanetObjectIdAsync(long planetId)
    {
        using IServiceScope scope = _factory.Services.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<WorldDbContext>().Planets.AsNoTracking()
            .Where(planet => planet.Id == planetId)
            .Select(planet => planet.CelestialObjectId)
            .SingleAsync(Token);
    }

    private async Task<(double X, double Y, double Z)> LocalAsync(WorldPlaceDto place)
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        SectorPlaceDto origin = (await scope.ServiceProvider.GetRequiredService<IWorldModule>()
            .GetSectorPlacesAsync([place.SectorId], Token))[place.SectorId];

        return (place.X - origin.X, place.Y - origin.Y, place.Z - origin.Z);
    }

    private async Task<FleetEntity> FleetRowAsync(long fleetId)
    {
        using IServiceScope scope = _factory.Services.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<FleetDbContext>().Fleets.AsNoTracking()
            .SingleAsync(entry => entry.Id == fleetId, Token);
    }

    private async Task<FlightPlanEntity> PlanAsync(long fleetId)
    {
        using IServiceScope scope = _factory.Services.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<FleetDbContext>().FlightPlans.AsNoTracking()
            .SingleAsync(entry => entry.FleetId == fleetId, Token);
    }

    private async Task<FleetFlightEntity> FlightAsync(long fleetId)
    {
        using IServiceScope scope = _factory.Services.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<FleetDbContext>().FleetFlights.AsNoTracking()
            .SingleAsync(entry => entry.FleetId == fleetId, Token);
    }

    private async Task<List<ScheduledEventEntity>> PendingAsync(string type)
    {
        using IServiceScope scope = _factory.Services.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<AetherisDbContext>().ScheduledEvents.AsNoTracking()
            .Where(entry => entry.Type == type && entry.Status == ScheduledEventStatus.Pending)
            .OrderBy(entry => entry.RunAt)
            .ToListAsync(Token);
    }

    private async Task<List<CombatFleetEntity>> CombatFleetsAsync(params long[] fleetIds)
    {
        using IServiceScope scope = _factory.Services.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<CombatDbContext>().CombatFleets.AsNoTracking()
            .Where(link => fleetIds.Contains(link.FleetId))
            .ToListAsync(Token);
    }

    private async Task<CombatBattleEntity> BattleAsync(long battleId)
    {
        using IServiceScope scope = _factory.Services.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<CombatDbContext>().Battles.AsNoTracking()
            .SingleAsync(entry => entry.Id == battleId, Token);
    }

    private async Task<int> BattleCountAsync()
    {
        using IServiceScope scope = _factory.Services.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<CombatDbContext>().Battles.CountAsync(Token);
    }

    private async Task<List<CombatFieldObjectEntity>> FieldObjectsAsync(long battleId)
    {
        using IServiceScope scope = _factory.Services.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<CombatDbContext>().FieldObjects.AsNoTracking()
            .Where(copied => copied.BattleId == battleId)
            .ToListAsync(Token);
    }

    private async Task ReplayContactAsync(long attackerFleetId, long targetFleetId, WorldPlaceDto place)
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        IGameClock clock = scope.ServiceProvider.GetRequiredService<IGameClock>();
        IScheduledEventHandler handler = Handler(scope.ServiceProvider, AttackOrderService.ContactEventType);

        await handler.HandleAsync(
            new ScheduledEvent(
                0,
                place.SectorId,
                AttackOrderService.ContactEventType,
                clock.GameNow,
                JsonSerializer.Serialize(new AttackContactPayload(
                    attackerFleetId,
                    targetFleetId,
                    place.X,
                    place.Y,
                    place.Z,
                    place.SectorId))),
            Token);
    }

    private static IScheduledEventHandler Handler(IServiceProvider services, string eventType) =>
        services.GetServices<IScheduledEventHandler>().Single(entry => entry.EventType == eventType);

    private async Task RunUntilAsync(DateTimeOffset moment)
    {
        DateTimeOffset now = _factory.Services.GetRequiredService<IGameClock>().GameNow;

        await ShiftedGameClock.RunDueEventsAsync(_factory, moment - now + TimeSpan.FromSeconds(1));
    }

    private async Task<JsonElement> CommandAsync(PlanetsTestPlayer player, string route, object body)
    {
        using HttpResponseMessage response = await SendAsync(player, route, body);
        string text = await response.Content.ReadAsStringAsync(Token);

        Assert.True(response.StatusCode == HttpStatusCode.OK, text);

        return JsonDocument.Parse(text).RootElement.Clone();
    }

    private static async Task<string> RefusalAsync(PlanetsTestPlayer player, string route, object body)
    {
        using HttpResponseMessage response = await SendAsync(player, route, body);

        return await response.Content.ReadAsStringAsync(Token);
    }

    private static Task<HttpResponseMessage> SendAsync(PlanetsTestPlayer player, string route, object body) =>
        TestAccounts.SendCommandAsync(player.Client, route, body, Guid.NewGuid().ToString("N"));

    private static object AttackPlan(long fleetId, Ship target, bool intercept) =>
        new
        {
            fleet_id = fleetId,
            intercept,
            orders = new object[]
            {
                new
                {
                    type_code = FlightOrderTypes.Attack,
                    target_kind = FlightTargetKinds.None,
                    parameters = JsonSerializer.Serialize(new AttackParameterBody
                    {
                        TargetFleetId = target.FleetId,
                        TargetPlayerId = target.Owner.Account.UserId,
                    }),
                },
            },
        };

    private static object WaitPlan(long fleetId, bool intercept) =>
        new
        {
            fleet_id = fleetId,
            intercept,
            orders = new object[]
            {
                new
                {
                    type_code = FlightOrderTypes.Wait,
                    target_kind = FlightTargetKinds.None,
                    duration_seconds = WaitSeconds,
                },
            },
        };

    private static object FlyPlan(long fleetId, int sectorId, double x, double y, double z, bool intercept) =>
        new
        {
            fleet_id = fleetId,
            intercept,
            orders = new object[]
            {
                new
                {
                    type_code = FlightOrderTypes.Fly,
                    target_kind = FlightTargetKinds.Point,
                    target_sector_id = sectorId,
                    target_x = x,
                    target_y = y,
                    target_z = z,
                },
            },
        };

    private static object PlanetFlyPlan(long fleetId, long objectId, bool intercept) =>
        new
        {
            fleet_id = fleetId,
            intercept,
            orders = new object[]
            {
                new
                {
                    type_code = FlightOrderTypes.Fly,
                    target_kind = FlightTargetKinds.Planet,
                    target_object_id = objectId,
                },
            },
        };

    private sealed record Ship(long FleetId, long ShipId, PlanetsTestPlayer Owner);
}

/// <summary>Counts how many times a battle asks the world for the bodies near the meeting.</summary>
public class BodyCallCounter : DispatchProxy
{
    private IWorldModule? _world;

    private int _calls;

    /// <summary>Gets the proxy that forwards to the real world and counts the body query.</summary>
    public IWorldModule Proxy => (IWorldModule)(object)this;

    /// <summary>Gets how many times the body query was called.</summary>
    public int Calls => _calls;

    /// <summary>Wraps the world so the body query can be counted.</summary>
    /// <param name="world">The world of the application.</param>
    /// <returns>The counter.</returns>
    public static BodyCallCounter Wrap(IWorldModule world)
    {
        ArgumentNullException.ThrowIfNull(world);

        IWorldModule proxy = Create<IWorldModule, BodyCallCounter>();
        BodyCallCounter counter = (BodyCallCounter)(object)proxy;
        counter._world = world;

        return counter;
    }

    /// <inheritdoc />
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        if (targetMethod is null || _world is null)
        {
            throw new InvalidOperationException("The proxy has no world.");
        }

        if (targetMethod.Name == nameof(IWorldModule.GetBodiesAndFieldsAsync))
        {
            _calls++;
        }

        try
        {
            return targetMethod.Invoke(_world, args);
        }
        catch (TargetInvocationException exception)
        {
            throw exception.InnerException ?? exception;
        }
    }
}
