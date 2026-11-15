using System.Net;
using System.Text.Json;
using Aetheris.Combat;
using Aetheris.Combat.Configuration;
using Aetheris.Combat.Data;
using Aetheris.Combat.Data.Entities;
using Aetheris.Combat.Services;
using Aetheris.Fleet;
using Aetheris.Fleet.Abstractions;
using Aetheris.Fleet.Api;
using Aetheris.Fleet.Data;
using Aetheris.Fleet.Data.Entities;
using Aetheris.Fleet.Services;
using Aetheris.Host.Data.Entities;
using Aetheris.Host.Scheduling;
using Aetheris.Tests.Infrastructure;
using Aetheris.Tests.Planets;
using Aetheris.World.Api;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using EngineBattleState = Aetheris.Combat.Engine.BattleState;

namespace Aetheris.Tests.Fleet;

/// <summary>
/// The life of a battle (task 00065): the deployment, the orders, the segments and the end, driven by the
/// events of the scheduler alone; the checks of the orders; what a side is told; the reinforcements.
/// </summary>
public sealed partial class BattleStartTests
{
    private const string WeaponCode = "part_m_13";
    private const string CarrierHullCode = "part_h_8";
    private const string StrikeDroneCode = "part_h_5";
    private const int DroneCount = 5;
    private const string CombatRoute = "/api/v1/combat";
    private const string FormationRoute = "/api/v1/combat/formation";
    private const string OrdersRoute = "/api/v1/combat/orders";
    private const string ReadyRoute = "/api/v1/combat/ready";
    private const string HoldRoute = "/api/v1/combat/hold";
    private const string SquadronsRoute = "/api/v1/combat/squadrons";
    private const int RunLimit = 24;
    private const double ShipsApart = 40d;

    /// <summary>A battle goes from the deployment to its end through the events of the scheduler, with nobody to push it.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task A_battle_runs_from_deployment_to_its_end_by_events_alone()
    {
        (long battleId, Ship attacker, Ship defender) = await OpenBattleAsync(maxCycles: 3);

        CombatBattleEntity opened = await BattleAsync(battleId);

        Assert.Equal(BattlePhases.Deploy, opened.Phase);
        Assert.Equal(0, opened.Cycle);
        ScheduledEventEntity first = Assert.Single(await PendingAsync(CombatCycleService.PhaseEndEventType));
        Assert.Equal(CombatCycleService.DedupeKey(battleId, BattlePhases.Deploy, 0), first.DedupeKey);
        Assert.Equal(1, await StateCountAsync(battleId));

        await RunUntilAsync(opened.PhaseEndsAt);

        CombatBattleEntity ordering = await BattleAsync(battleId);
        Assert.Equal(BattlePhases.Orders, ordering.Phase);
        Assert.Equal(0, ordering.Cycle);

        int guard = 0;

        while ((await BattleAsync(battleId)).State == BattleStates.Active && guard++ < RunLimit)
        {
            await RunUntilAsync((await BattleAsync(battleId)).PhaseEndsAt);
        }

        CombatBattleEntity finished = await BattleAsync(battleId);

        Assert.Equal(BattleStates.Finished, finished.State);
        Assert.Equal(BattlePhases.Finished, finished.Phase);
        Assert.Equal(3, finished.Cycle);
        Assert.Equal(finished.Cycle + 1, await StateCountAsync(battleId));
        Assert.Equal(finished.Cycle, await SegmentCountAsync(battleId));
        Assert.Equal(FleetStates.Stationed, (await FleetRowAsync(attacker.FleetId)).StateCode);
        Assert.Equal(FleetStates.Stationed, (await FleetRowAsync(defender.FleetId)).StateCode);
        Assert.All(await CombatFleetsAsync(attacker.FleetId, defender.FleetId), link => Assert.Equal(finished.Cycle, link.LeftCycle));
        Assert.Empty(await PendingAsync(CombatCycleService.PhaseEndEventType));
    }

    /// <summary>Every side ready ends the phase at once, and the event planned for its end is cancelled.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task When_every_side_is_ready_the_phase_ends_at_once_and_its_event_is_cancelled()
    {
        (long battleId, Ship attacker, Ship defender) = await OpenBattleAsync(maxCycles: 3);

        JsonElement afterFirst = await CommandAsync(attacker.Owner, ReadyRoute, new { battle_id = battleId, ready = true });
        Assert.Equal(BattlePhases.Deploy, afterFirst.GetProperty("phase").GetString());
        Assert.True(afterFirst.GetProperty("ready").GetBoolean());

        JsonElement afterSecond = await CommandAsync(defender.Owner, ReadyRoute, new { battle_id = battleId, ready = true });

        Assert.Equal(BattlePhases.Orders, afterSecond.GetProperty("phase").GetString());
        Assert.False(afterSecond.GetProperty("ready").GetBoolean());
        ScheduledEventEntity pending = Assert.Single(await PendingAsync(CombatCycleService.PhaseEndEventType));
        Assert.Equal(CombatCycleService.DedupeKey(battleId, BattlePhases.Orders, 0), pending.DedupeKey);
    }

    /// <summary>An event of a phase that is already over does nothing.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task An_event_of_a_phase_that_is_over_is_ignored()
    {
        (long battleId, _, _) = await OpenBattleAsync(maxCycles: 3);
        CombatBattleEntity before = await BattleAsync(battleId);

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            CombatCycleService cycles = scope.ServiceProvider.GetRequiredService<CombatCycleService>();
            CombatUnitOfWork unit = scope.ServiceProvider.GetRequiredService<CombatUnitOfWork>();

            // The event names the orders of the fifth cycle, and the battle is in its deployment.
            await unit.RunAsync(
                async () =>
                {
                    await cycles.AdvanceAsync(new PhaseEndPayload(battleId, BattlePhases.Orders, 5), Token);

                    return 0;
                },
                Token);
        }

        CombatBattleEntity after = await BattleAsync(battleId);

        Assert.Equal(before.Phase, after.Phase);
        Assert.Equal(before.Cycle, after.Cycle);
        Assert.Equal(before.Version, after.Version);
    }

    /// <summary>The orders are refused when they break a rule, and a good order is kept for the cycle.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task A_bad_order_is_refused_and_a_good_one_is_kept()
    {
        (long battleId, Ship attacker, Ship defender) = await OpenBattleAsync(maxCycles: 3);
        JsonElement view = await ReadBattleAsync(attacker.Owner, battleId);
        long squadronId = view.GetProperty("my_squadrons")[0].GetProperty("id").GetInt64();
        JsonElement foreign = await ReadBattleAsync(defender.Owner, battleId);
        long foreignSquadron = foreign.GetProperty("my_squadrons")[0].GetProperty("id").GetInt64();
        await RunUntilAsync((await BattleAsync(battleId)).PhaseEndsAt);
        await Task.Delay(TimeSpan.FromSeconds(3), Token);

        using HttpResponseMessage strange = await SendCommandAsync(attacker.Owner, OrdersRoute, new { battle_id = battleId, orders = new[] { Order(foreignSquadron) } });
        using HttpResponseMessage offField = await SendCommandAsync(attacker.Owner, OrdersRoute, new { battle_id = battleId, orders = new[] { Order(squadronId, route: [new { x = -5d, y = 10d }]) } });
        using HttpResponseMessage blind = await SendCommandAsync(attacker.Owner, OrdersRoute, new { battle_id = battleId, orders = new[] { Order(squadronId, focus: defender.ShipId) } });
        using HttpResponseMessage unknownBehavior = await SendCommandAsync(attacker.Owner, OrdersRoute, new { battle_id = battleId, orders = new[] { Order(squadronId, behavior: "behavior_999") } });

        Assert.Equal(CombatErrorCodes.OrderInvalid, await TestAccounts.ReadErrorAsync(strange));
        Assert.Equal(CombatErrorCodes.OrderInvalid, await TestAccounts.ReadErrorAsync(offField));
        Assert.Equal(CombatErrorCodes.TargetNotVisible, await TestAccounts.ReadErrorAsync(blind));
        Assert.Equal(CombatErrorCodes.OrderInvalid, await TestAccounts.ReadErrorAsync(unknownBehavior));

        await Task.Delay(TimeSpan.FromSeconds(3), Token);
        JsonElement kept = await CommandAsync(attacker.Owner, OrdersRoute, new { battle_id = battleId, orders = new[] { Order(squadronId, route: [new { x = 1000d, y = 1000d }], retreat: false) } });
        JsonElement order = kept.GetProperty("my_squadrons")[0].GetProperty("order");

        Assert.Equal(1000d, order.GetProperty("route")[0].GetProperty("x").GetDouble());
    }

    /// <summary>The place of a squadron is set only in the deployment and only inside the zone.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task A_squadron_is_placed_only_in_the_deployment_and_inside_the_zone()
    {
        (long battleId, Ship attacker, _) = await OpenBattleAsync(maxCycles: 3);
        JsonElement view = await ReadBattleAsync(attacker.Owner, battleId);
        long squadronId = view.GetProperty("my_squadrons")[0].GetProperty("id").GetInt64();

        using HttpResponseMessage outside = await SendCommandAsync(attacker.Owner, OrdersRoute, new { battle_id = battleId, orders = new[] { Order(squadronId, deployX: 1.5f) } });
        Assert.Equal(CombatErrorCodes.OutsideZone, await TestAccounts.ReadErrorAsync(outside));

        JsonElement placed = await CommandAsync(attacker.Owner, OrdersRoute, new { battle_id = battleId, orders = new[] { Order(squadronId, deployX: 0.2f, deployY: 0.7f) } });
        JsonElement squadron = placed.GetProperty("my_squadrons")[0];

        Assert.Equal(0.2f, squadron.GetProperty("deploy_x").GetSingle());
        Assert.Equal(0.7f, squadron.GetProperty("deploy_y").GetSingle());

        await CommandAsync(attacker.Owner, ReadyRoute, new { battle_id = battleId, ready = true });
        await CommandAsync((await DefenderOfAsync(battleId)).Owner, ReadyRoute, new { battle_id = battleId, ready = true });
        await Task.Delay(TimeSpan.FromSeconds(3), Token);

        using HttpResponseMessage late = await SendCommandAsync(attacker.Owner, OrdersRoute, new { battle_id = battleId, orders = new[] { Order(squadronId, deployX: 0.1f) } });
        Assert.Equal(CombatErrorCodes.PhaseInvalid, await TestAccounts.ReadErrorAsync(late));
    }

    /// <summary>The formation of a fleet is switched only in the deployment.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task The_formation_is_switched_only_in_the_deployment()
    {
        (long battleId, Ship attacker, Ship defender) = await OpenBattleAsync(maxCycles: 3);

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            BattleFormationService formations = scope.ServiceProvider.GetRequiredService<BattleFormationService>();
            await formations.CreateAsync(attacker.Owner.Account.UserId, attacker.FleetId, "Друга", null, Token).ContinueWith(
                _ => Task.CompletedTask,
                TaskScheduler.Default);
        }

        JsonElement view = await ReadBattleAsync(attacker.Owner, battleId);
        IReadOnlyList<BattleFormationDto> all;

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            all = await scope.ServiceProvider.GetRequiredService<IFleetModule>().GetBattleFormationsAsync(attacker.FleetId, Token);
        }

        long formationId = all.First(entry => entry.IsDefault).Id;
        await Task.Delay(TimeSpan.FromSeconds(3), Token);

        JsonElement switched = await CommandAsync(attacker.Owner, FormationRoute, new { battle_id = battleId, fleet_id = attacker.FleetId, formation_id = formationId });

        Assert.Single(switched.GetProperty("my_squadrons").EnumerateArray());
        Assert.NotEqual(view.GetProperty("my_squadrons")[0].GetProperty("id").GetInt64(), switched.GetProperty("my_squadrons")[0].GetProperty("id").GetInt64());

        using HttpResponseMessage unknown = await SendCommandAsync(attacker.Owner, FormationRoute, new { battle_id = battleId, fleet_id = attacker.FleetId, formation_id = 99999999L });
        Assert.Equal(CombatErrorCodes.OrderInvalid, await TestAccounts.ReadErrorAsync(unknown));

        await CommandAsync(attacker.Owner, ReadyRoute, new { battle_id = battleId, ready = true });
        await CommandAsync(defender.Owner, ReadyRoute, new { battle_id = battleId, ready = true });
        await Task.Delay(TimeSpan.FromSeconds(3), Token);

        using HttpResponseMessage late = await SendCommandAsync(attacker.Owner, FormationRoute, new { battle_id = battleId, fleet_id = attacker.FleetId, formation_id = formationId });
        Assert.Equal(CombatErrorCodes.PhaseInvalid, await TestAccounts.ReadErrorAsync(late));
    }

    /// <summary>A ship cannot get more rounds than the fleet carries.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task A_split_of_the_hold_over_what_the_fleet_carries_is_refused()
    {
        (long battleId, Ship attacker, _) = await OpenBattleAsync(maxCycles: 3);

        using HttpResponseMessage over = await SendCommandAsync(
            attacker.Owner,
            HoldRoute,
            new { battle_id = battleId, fleet_id = attacker.FleetId, ships = new[] { new { ship_id = attacker.ShipId, ammo = new[] { new { part_type_id = 1, quantity = 1_000_000L } } } } });

        Assert.Equal(CombatErrorCodes.HoldOverCapacity, await TestAccounts.ReadErrorAsync(over));
    }

    /// <summary>A squadron is split into two and merged back.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task A_squadron_is_split_and_merged_back()
    {
        (long battleId, Ship attacker, _) = await OpenBattleAsync(maxCycles: 3, shipsPerFleet: 2);
        JsonElement view = await ReadBattleAsync(attacker.Owner, battleId);
        JsonElement squadron = view.GetProperty("my_squadrons")[0];
        long squadronId = squadron.GetProperty("id").GetInt64();
        long[] ships = [.. squadron.GetProperty("ship_ids").EnumerateArray().Select(entry => entry.GetInt64())];

        Assert.Equal(2, ships.Length);

        JsonElement split = await CommandAsync(attacker.Owner, SquadronsRoute, new { battle_id = battleId, action = "split", squadron_id = squadronId, ship_ids = new[] { ships[1] } });

        Assert.Equal(2, split.GetProperty("my_squadrons").GetArrayLength());

        using HttpResponseMessage all = await SendCommandAsync(attacker.Owner, SquadronsRoute, new { battle_id = battleId, action = "split", squadron_id = squadronId, ship_ids = new[] { ships[0] } });
        Assert.Equal(CombatErrorCodes.SquadronInvalid, await TestAccounts.ReadErrorAsync(all));

        long second = split.GetProperty("my_squadrons").EnumerateArray().Single(entry => entry.GetProperty("id").GetInt64() != squadronId).GetProperty("id").GetInt64();
        JsonElement merged = await CommandAsync(attacker.Owner, SquadronsRoute, new { battle_id = battleId, action = "merge", squadron_id = second, target_squadron_id = squadronId });

        Assert.Single(merged.GetProperty("my_squadrons").EnumerateArray());
    }

    /// <summary>The squadrons arranged in a battle are saved as a battle formation of the fleet.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task The_arrangement_made_in_a_battle_is_saved_as_a_formation_of_the_fleet()
    {
        (long battleId, Ship attacker, _) = await OpenBattleAsync(maxCycles: 3, shipsPerFleet: 2);
        JsonElement view = await ReadBattleAsync(attacker.Owner, battleId);
        JsonElement squadron = view.GetProperty("my_squadrons")[0];
        long[] ships = [.. squadron.GetProperty("ship_ids").EnumerateArray().Select(entry => entry.GetInt64())];

        await CommandAsync(
            attacker.Owner,
            SquadronsRoute,
            new { battle_id = battleId, action = "split", squadron_id = squadron.GetProperty("id").GetInt64(), ship_ids = new[] { ships[1] } });

        long formationId;

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            formationId = (await scope.ServiceProvider.GetRequiredService<IFleetModule>().GetBattleFormationsAsync(attacker.FleetId, Token)).First(entry => entry.IsDefault).Id;
        }

        await CommandAsync(attacker.Owner, "/api/v1/combat/formation/save", new { battle_id = battleId, fleet_id = attacker.FleetId, formation_id = formationId });

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            BattleFormationDto saved = (await scope.ServiceProvider.GetRequiredService<IFleetModule>().GetBattleFormationsAsync(attacker.FleetId, Token)).Single(entry => entry.Id == formationId);

            Assert.Equal(2, saved.Squadrons.Count);
            Assert.Equal(ships.Order(), saved.Squadrons.SelectMany(entry => entry.ShipIds).Order());
            Assert.True(saved.Version > 1);
        }
    }

    /// <summary>
    /// What a side is told holds only its own ships and what it sees: the other side's squadrons and orders
    /// are not in the answer, and the enemy ships are the ones the radar of the side reaches.
    /// </summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task A_side_is_not_told_about_what_it_does_not_see()
    {
        (long battleId, Ship attacker, Ship defender) = await OpenBattleAsync(maxCycles: 3);

        JsonElement mine = await ReadBattleAsync(attacker.Owner, battleId);
        JsonElement theirs = await ReadBattleAsync(defender.Owner, battleId);

        Assert.Equal("attacker", mine.GetProperty("my_role").GetString());
        Assert.Equal("defender", theirs.GetProperty("my_role").GetString());
        Assert.NotEqual(mine.GetProperty("my_zone").GetProperty("edge").GetString(), theirs.GetProperty("my_zone").GetProperty("edge").GetString());

        long[] attackerShips = [.. mine.GetProperty("my_squadrons").EnumerateArray().SelectMany(entry => entry.GetProperty("ship_ids").EnumerateArray()).Select(entry => entry.GetInt64())];

        Assert.Equal([attacker.ShipId], attackerShips);

        using IServiceScope scope = _factory.Services.CreateScope();
        CombatDbContext combat = scope.ServiceProvider.GetRequiredService<CombatDbContext>();
        BattleStateStore states = scope.ServiceProvider.GetRequiredService<BattleStateStore>();
        EngineBattleState state = (await states.ReadAsync(battleId, 0, Token))!;
        CombatSideEntity side = await (
                from link in combat.CombatFleets.AsNoTracking()
                join entry in combat.Sides.AsNoTracking() on link.SideId equals entry.Id
                where link.FleetId == attacker.FleetId
                select entry)
            .SingleAsync(Token);
        HashSet<long> seen = BattleViewBuilder.EnemiesSeenBy(state, checked((int)side.Id), CombatSettings.FromConfig(scope.ServiceProvider.GetRequiredService<Aetheris.Core.Configuration.IGameConfig>()).ToEngine());
        long[] listed = [.. mine.GetProperty("visible_enemies").EnumerateArray().Select(entry => entry.GetProperty("ship_id").GetInt64())];

        Assert.Equal(seen.Order(), listed.Order());
        Assert.Equal(seen.Contains(defender.ShipId), listed.Contains(defender.ShipId));

        // The segment of a cycle that is not counted yet is not in the answer.
        using HttpResponseMessage none = await attacker.Owner.Client.GetAsync($"{CombatRoute}/{battleId}/segments/0", Token);
        Assert.Equal(CombatErrorCodes.SegmentUnknown, await TestAccounts.ReadErrorAsync(none));

        // A player who has no fleet in the battle is not let in.
        using PlanetsTestPlayer stranger = await FoundAsync();
        using HttpResponseMessage refused = await stranger.Client.GetAsync($"{CombatRoute}/{battleId}", Token);
        Assert.Equal(CombatErrorCodes.NotParticipant, await TestAccounts.ReadErrorAsync(refused));
    }

    /// <summary>A segment can be counted again from the state kept for its cycle and gives the same state.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task A_segment_counted_again_from_the_kept_state_gives_the_same_result()
    {
        (long battleId, _, _) = await OpenBattleAsync(maxCycles: 3);
        await RunUntilAsync((await BattleAsync(battleId)).PhaseEndsAt);
        await RunUntilAsync((await BattleAsync(battleId)).PhaseEndsAt);

        using IServiceScope scope = _factory.Services.CreateScope();
        BattleStateStore states = scope.ServiceProvider.GetRequiredService<BattleStateStore>();
        BattleSetupService setup = scope.ServiceProvider.GetRequiredService<BattleSetupService>();
        EngineBattleState start = (await states.ReadAsync(battleId, 0, Token))!;
        EngineBattleState kept = (await states.ReadAsync(battleId, 1, Token))!;
        Aetheris.Combat.Engine.CombatSettings engine = setup.Settings().ToEngine();

        Aetheris.Combat.Engine.SegmentResult again = Aetheris.Combat.Engine.SegmentSimulator.Run(start, new Aetheris.Combat.Engine.SegmentInput(setup.Settings().SegmentSeconds), engine);
        EngineBattleState next = Aetheris.Combat.Engine.CycleEnd.Apply(again.NewState, engine) with { Cycle = 1 };

        Assert.Equal(Aetheris.Combat.Engine.BattleJson.WriteState(kept), Aetheris.Combat.Engine.BattleJson.WriteState(next));
    }

    /// <summary>A fleet that joins a running battle enters on the cycle after the one that is counted.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task A_reinforcement_enters_the_field_on_the_next_cycle()
    {
        (long battleId, Ship attacker, _) = await OpenBattleAsync(maxCycles: 4);
        using PlanetsTestPlayer helper = await FoundAsync();
        Ship reinforcement = await FleetAsync(helper, (DriveCode, 1), (RadarCode, 1), (WeaponCode, 1));
        WorldPlaceDto home = await HomeAsync(attacker.Owner);
        await ParkAsync(reinforcement.FleetId, home, 0d);

        await RunUntilAsync((await BattleAsync(battleId)).PhaseEndsAt);

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            Assert.True(await scope.ServiceProvider.GetRequiredService<IBattleStart>().JoinBattleAsync(battleId, reinforcement.FleetId, new BattleApproach(0d, 1d, 0d), Token));
        }

        CombatBattleEntity running = await BattleAsync(battleId);
        CombatFleetEntity link = (await CombatFleetsAsync(reinforcement.FleetId)).Single();

        Assert.Equal(running.Cycle + 1, link.EnteredCycle);
        Assert.Equal(Math.PI / 2d, link.ApproachBearing!.Value, 6);

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            Dictionary<long, DeploymentZone> entry = await scope.ServiceProvider.GetRequiredService<BattleSetupService>().ReadEntryZonesAsync(battleId, Token);

            Assert.Equal(BattleFactory.SouthEdge, entry[reinforcement.FleetId].Edge);
        }

        await RunUntilAsync(running.PhaseEndsAt);

        CombatBattleEntity next = await BattleAsync(battleId);

        if (next.State == BattleStates.Active)
        {
            using IServiceScope scope = _factory.Services.CreateScope();
            EngineBattleState state = (await scope.ServiceProvider.GetRequiredService<BattleStateStore>().ReadAsync(battleId, next.Cycle, Token))!;

            Assert.Contains(state.Ships, ship => ship.ShipId == reinforcement.ShipId);
        }
    }

    /// <summary>
    /// A carrier takes its drones into the battle: the ship is a carrier with a pattern for every drone hull,
    /// the drones are in its hold when the battle begins, and an order to launch puts them on the field.
    /// </summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task A_carrier_takes_its_drones_into_the_battle_and_launches_them()
    {
        (long battleId, Ship attacker, _) = await OpenBattleAsync(maxCycles: 3, carrierDrones: DroneCount);

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EngineBattleState start = (await scope.ServiceProvider.GetRequiredService<BattleStateStore>().ReadAsync(battleId, 0, Token))!;
            Aetheris.Combat.Engine.ShipState carrier = start.Ships.Single(ship => ship.ShipId == attacker.ShipId);

            Assert.True(carrier.IsCarrier);
            Assert.NotNull(carrier.DronePatterns);
            Assert.Equal(3, carrier.DronePatterns!.Count);
            Assert.Equal(DroneCount, Assert.Single(carrier.HoldDrones).Value);
            Assert.Empty(start.Drones);

            CombatDbContext combat = scope.ServiceProvider.GetRequiredService<CombatDbContext>();
            CombatShipHoldEntity row = await combat.ShipHolds.AsNoTracking().SingleAsync(entry => entry.BattleId == battleId && entry.ShipId == attacker.ShipId && entry.Kind == "drone", Token);

            Assert.Equal(DroneCount, row.Quantity);
        }

        JsonElement view = await ReadBattleAsync(attacker.Owner, battleId);
        long squadronId = view.GetProperty("my_squadrons")[0].GetProperty("id").GetInt64();
        await CommandAsync(attacker.Owner, ReadyRoute, new { battle_id = battleId, ready = true });
        await CommandAsync((await DefenderOfAsync(battleId)).Owner, ReadyRoute, new { battle_id = battleId, ready = true });
        await CommandAsync(
            attacker.Owner,
            OrdersRoute,
            new { battle_id = battleId, orders = new[] { new { squadron_id = squadronId, route = Array.Empty<object>(), drone_command = "launch", retreat = false } } });
        await RunUntilAsync((await BattleAsync(battleId)).PhaseEndsAt);

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EngineBattleState next = (await scope.ServiceProvider.GetRequiredService<BattleStateStore>().ReadAsync(battleId, 1, Token))!;

            Assert.Equal(DroneCount, next.Drones.Count(drone => !drone.Destroyed && drone.CarrierShipId == attacker.ShipId));
            Assert.DoesNotContain(next.Ships.Single(ship => ship.ShipId == attacker.ShipId).HoldDrones, entry => entry.Value > 0);
        }
    }

    /// <summary>The limit of the cycles ends a battle that nobody won, and the defender wins.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task The_limit_of_the_cycles_ends_the_battle_and_the_defender_wins()
    {
        (long battleId, _, _) = await OpenBattleAsync(maxCycles: 1);
        int guard = 0;

        while ((await BattleAsync(battleId)).State == BattleStates.Active && guard++ < RunLimit)
        {
            await RunUntilAsync((await BattleAsync(battleId)).PhaseEndsAt);
        }

        using IServiceScope scope = _factory.Services.CreateScope();
        List<CombatSideEntity> sides = await scope.ServiceProvider.GetRequiredService<CombatDbContext>().Sides.AsNoTracking()
            .Where(entry => entry.BattleId == battleId)
            .ToListAsync(Token);

        Assert.Equal(BattleStates.Finished, (await BattleAsync(battleId)).State);

        // The ships stand in zones far apart and see nothing, so nobody wins on the field: the defender wins by the limit.
        Assert.True(sides.Single(entry => entry.Role == BattleRoles.Defender).Winner);
        Assert.False(sides.Single(entry => entry.Role == BattleRoles.Attacker).Winner);
    }

    /// <summary>The read of a battle costs the same commands whatever the number of the ships.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task Reading_a_battle_costs_the_same_queries_for_any_number_of_ships()
    {
        (long smallBattle, Ship smallAttacker, _) = await OpenBattleAsync(maxCycles: 3, shipsPerFleet: 1);

        // The first read puts the formations of a fleet in step with the ships added behind their back; the second is the cost to compare.
        await ReadBattleCostAsync(smallAttacker.Owner, smallBattle);
        int small = await ReadBattleCostAsync(smallAttacker.Owner, smallBattle);
        (long bigBattle, Ship bigAttacker, _) = await OpenBattleAsync(maxCycles: 3, shipsPerFleet: 6, apart: 200_000d);
        await ReadBattleCostAsync(bigAttacker.Owner, bigBattle);
        int big = await ReadBattleCostAsync(bigAttacker.Owner, bigBattle);

        Assert.True(small > 0);
        Assert.Equal(small, big);
    }

    private async Task<int> ReadBattleCostAsync(PlanetsTestPlayer player, long battleId)
    {
        using HttpResponseMessage response = await player.Client.GetAsync($"{CombatRoute}/{battleId}", Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        string timing = response.Headers.GetValues(Aetheris.Host.Observability.RequestTraceMiddleware.ServerTimingHeader).Single();
        System.Text.RegularExpressions.Match count = System.Text.RegularExpressions.Regex.Match(timing, "desc=\"(?<count>\\d+) ");

        Assert.True(count.Success);

        return int.Parse(count.Groups["count"].Value, System.Globalization.CultureInfo.InvariantCulture);
    }

    private async Task<Ship> DefenderOfAsync(long battleId)
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        CombatDbContext combat = scope.ServiceProvider.GetRequiredService<CombatDbContext>();
        long fleetId = await (
                from link in combat.CombatFleets.AsNoTracking()
                join side in combat.Sides.AsNoTracking() on link.SideId equals side.Id
                where link.BattleId == battleId && side.Role == BattleRoles.Defender
                select link.FleetId)
            .SingleAsync(Token);

        return _openedFleets[fleetId];
    }

    private readonly Dictionary<long, Ship> _openedFleets = [];

    /// <summary>
    /// Opens a battle between two fleets that stand at one place, through the battle contract.
    /// </summary>
    private async Task<(long BattleId, Ship Attacker, Ship Defender)> OpenBattleAsync(int maxCycles, int shipsPerFleet = 1, double apart = 0d, long carrierDrones = 0)
    {
        await ResetAsync();
        await AllowAttacksAsync();

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            await AetherisTestFactory.SetParameterAsync(scope.ServiceProvider, CombatConfigKeys.MaxCycles, maxCycles.ToString(System.Globalization.CultureInfo.InvariantCulture));
            await AetherisTestFactory.SetParameterAsync(scope.ServiceProvider, CombatConfigKeys.OrderIntervalSeconds, "0");
        }

        PlanetsTestPlayer attackerPlayer = await FoundAsync();
        PlanetsTestPlayer defenderPlayer = await FoundAsync();
        Ship attacker = carrierDrones > 0
            ? await FleetOfHullAsync(attackerPlayer, CarrierHullCode, StrikeDroneCode, carrierDrones, [(DriveCode, 1), (RadarCode, 1)])
            : await FleetAsync(attackerPlayer, (DriveCode, 1), (RadarCode, 1), (WeaponCode, 1));
        Ship defender = await FleetAsync(defenderPlayer, (DriveCode, 1), (RadarCode, 1), (WeaponCode, 1));
        WorldPlaceDto home = await HomeAsync(attackerPlayer);
        await ParkAsync(attacker.FleetId, home, apart);
        await ParkAsync(defender.FleetId, home, 0d);

        if (shipsPerFleet > 1)
        {
            await AddShipsAsync(attacker, shipsPerFleet - 1);
            await AddShipsAsync(defender, shipsPerFleet - 1);
        }

        _openedFleets[attacker.FleetId] = attacker;
        _openedFleets[defender.FleetId] = defender;

        long battleId;

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            battleId = await scope.ServiceProvider.GetRequiredService<IBattleStart>().CreateBattleAsync(
                new CreateBattleRequest(attacker.FleetId, defender.FleetId, home.X, home.Y, home.Z, home.SectorId, ApproachAxis, 0d, 0d),
                Token);
        }

        return (battleId, attacker, defender);
    }

    private async Task<JsonElement> ReadBattleAsync(PlanetsTestPlayer player, long battleId)
    {
        using HttpResponseMessage response = await player.Client.GetAsync($"{CombatRoute}/{battleId}", Token);
        string text = await response.Content.ReadAsStringAsync(Token);

        Assert.True(response.StatusCode == HttpStatusCode.OK, text);

        return JsonDocument.Parse(text).RootElement.Clone();
    }

    private Task<HttpResponseMessage> SendCommandAsync(PlanetsTestPlayer player, string route, object body) =>
        TestAccounts.SendCommandAsync(player.Client, route, body, Guid.NewGuid().ToString("N"));

    private static object Order(
        long squadronId,
        object[]? route = null,
        string? behavior = null,
        long? focus = null,
        bool retreat = false,
        float? deployX = null,
        float? deployY = null) => new
        {
            squadron_id = squadronId,
            route = route ?? [],
            behavior_code = behavior,
            focus_ship_id = focus,
            retreat,
            deploy_x = deployX,
            deploy_y = deployY,
        };

    private async Task<int> StateCountAsync(long battleId)
    {
        using IServiceScope scope = _factory.Services.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<CombatDbContext>().States.CountAsync(entry => entry.BattleId == battleId, Token);
    }

    private async Task<int> SegmentCountAsync(long battleId)
    {
        using IServiceScope scope = _factory.Services.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<CombatDbContext>().Segments.CountAsync(entry => entry.BattleId == battleId, Token);
    }
}
