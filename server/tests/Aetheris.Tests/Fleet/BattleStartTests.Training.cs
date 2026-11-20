using System.Net;
using System.Text.Json;
using Aetheris.Combat;
using Aetheris.Combat.Configuration;
using Aetheris.Combat.Data;
using Aetheris.Combat.Data.Entities;
using Aetheris.Combat.Services;
using Aetheris.Fleet.Data;
using Aetheris.Tests.Infrastructure;
using Aetheris.Tests.Planets;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Aetheris.Tests.Fleet;

/// <summary>
/// The training battle (task 00074): fleets that exist only in a session, a real battle by the cycles of every battle, and nothing of it
/// left in the game.
/// </summary>
public sealed partial class BattleStartTests
{
    private const string TrainingRoute = "/api/v1/combat/training";
    private const string TrainingStartRoute = "/api/v1/combat/training/start";
    private const string TrainingRepeatRoute = "/api/v1/combat/training/repeat";
    private const string TrainingAbortRoute = "/api/v1/combat/training/abort";
    private const int TrainingShips = 3;

    /// <summary>The screen reads the projects of the player, the rounds, the drones, the limits and no session before the first start.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task The_training_overview_lists_the_projects_of_the_player_and_no_session_at_first()
    {
        (PlanetsTestPlayer player, long designId) = await TrainingPlayerAsync();

        JsonElement overview = await ReadAsync(player, TrainingRoute);

        Assert.Contains(overview.GetProperty("designs").EnumerateArray(), design => design.GetProperty("design_id").GetInt64() == designId);
        Assert.True(overview.GetProperty("ship_max").GetInt32() >= 1);
        Assert.True(overview.GetProperty("squadron_max").GetInt32() >= 1);
        Assert.Equal(JsonValueKind.Null, overview.GetProperty("session").ValueKind);
        Assert.Equal(JsonValueKind.Array, overview.GetProperty("ammunition").ValueKind);
        Assert.Equal(JsonValueKind.Array, overview.GetProperty("drones").ValueKind);
    }

    /// <summary>A setup that names a project the player does not have, no ships, too many ships or a hold that cannot be is refused.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task A_training_setup_that_cannot_be_fought_is_refused()
    {
        (PlanetsTestPlayer player, long designId) = await TrainingPlayerAsync();
        int shipMax = (await ReadAsync(player, TrainingRoute)).GetProperty("ship_max").GetInt32();

        using HttpResponseMessage foreign = await SendCommandAsync(player, TrainingStartRoute, Setup(designId: long.MaxValue, count: 1));
        using HttpResponseMessage empty = await SendCommandAsync(player, TrainingStartRoute, new { player = new { ships = Array.Empty<object>() }, enemy = new { mirror = true } });
        using HttpResponseMessage many = await SendCommandAsync(player, TrainingStartRoute, Setup(designId, shipMax + 1));
        using HttpResponseMessage badHold = await SendCommandAsync(player, TrainingStartRoute, new
        {
            player = new { ships = new[] { new { design_id = designId, count = 1 } }, hold = new[] { new { kind = "ammo", part_type_id = int.MaxValue, quantity = 5 } } },
            enemy = new { mirror = true },
        });
        using HttpResponseMessage badSquadron = await SendCommandAsync(player, TrainingStartRoute, new
        {
            player = new
            {
                ships = new[] { new { design_id = designId, count = 2 } },
                squadrons = new[] { new { name = "", behavior_code = "behavior_1", target_rule_code = "target_rule_1", deploy_x = 0.5f, deploy_y = 0.5f, ships = new[] { new { design_id = designId, count = 1 } } } },
            },
            enemy = new { mirror = true },
        });

        Assert.Equal(CombatErrorCodes.TrainingDesignUnknown, await TestAccounts.ReadErrorAsync(foreign));
        Assert.Equal(CombatErrorCodes.TrainingEmpty, await TestAccounts.ReadErrorAsync(empty));
        Assert.Equal(CombatErrorCodes.TrainingShipLimit, await TestAccounts.ReadErrorAsync(many));
        Assert.Equal(CombatErrorCodes.TrainingHoldInvalid, await TestAccounts.ReadErrorAsync(badHold));
        Assert.Equal(CombatErrorCodes.TrainingSquadronInvalid, await TestAccounts.ReadErrorAsync(badSquadron));
    }

    /// <summary>A training battle is a battle with fleets that are in no table of the fleets, and the player sees it as his own.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task A_training_battle_starts_with_fleets_that_exist_only_in_the_session()
    {
        (PlanetsTestPlayer player, long designId) = await TrainingPlayerAsync();
        (int fleetsBefore, int shipsBefore) = await FleetRowCountsAsync();

        JsonElement started = await CommandAsync(player, TrainingStartRoute, Setup(designId, TrainingShips));
        long battleId = started.GetProperty("battle_id").GetInt64();
        JsonElement view = await ReadBattleAsync(player, battleId);

        Assert.True(view.GetProperty("is_training").GetBoolean());
        Assert.Equal(BattlePhases.Deploy, view.GetProperty("phase").GetString());
        Assert.Equal(TrainingShips, view.GetProperty("my_squadrons").EnumerateArray().Sum(squadron => squadron.GetProperty("ships").GetArrayLength()));
        Assert.Equal((fleetsBefore, shipsBefore), await FleetRowCountsAsync());

        CombatBattleEntity battle = await BattleAsync(battleId);

        Assert.True(battle.IsTraining);
        Assert.All(await TrainingFleetsAsync(battleId), link => Assert.True(link.FleetId < 0));

        JsonElement active = await ReadAsync(player, CombatRoute + "/active");

        Assert.True(active.EnumerateArray().Single().GetProperty("is_training").GetBoolean());
    }

    /// <summary>The player and the enemy fight a whole battle by the events, and it leaves a summary and no trace in the game.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task A_training_battle_runs_to_its_end_and_leaves_a_summary_and_nothing_in_the_game()
    {
        (PlanetsTestPlayer player, long designId) = await TrainingPlayerAsync();
        await EnsureMailAsync();
        (int fleetsBefore, int shipsBefore) = await FleetRowCountsAsync();
        int lettersBefore = await ReportLettersAsync();
        string stateBefore = await RealFleetStateAsync(designId);

        long battleId = (await CommandAsync(player, TrainingStartRoute, Setup(designId, TrainingShips))).GetProperty("battle_id").GetInt64();
        int guard = 0;

        while ((await BattleAsync(battleId)).State == BattleStates.Active && guard++ < RunLimit)
        {
            await RunUntilAsync((await BattleAsync(battleId)).PhaseEndsAt);
        }

        Assert.Equal(BattleStates.Finished, (await BattleAsync(battleId)).State);

        JsonElement session = (await ReadAsync(player, TrainingRoute)).GetProperty("session");

        Assert.Equal("finished", session.GetProperty("state").GetString());

        JsonElement summary = session.GetProperty("summary");

        Assert.Contains(summary.GetProperty("result").GetString(), new[] { "victory", "defeat", "draw" });
        Assert.Equal(TrainingShips, summary.GetProperty("player").EnumerateArray().Sum(line => line.GetProperty("total").GetInt32()));
        Assert.Equal(TrainingShips, summary.GetProperty("enemy").EnumerateArray().Sum(line => line.GetProperty("total").GetInt32()));
        Assert.True(summary.GetProperty("cycles").GetInt32() >= 1);

        Assert.Equal((fleetsBefore, shipsBefore), await FleetRowCountsAsync());
        Assert.Equal(lettersBefore, await ReportLettersAsync());
        Assert.Equal(stateBefore, await RealFleetStateAsync(designId));
    }

    /// <summary>The enemy acts for itself: it is never there to answer, and the player alone ends a phase by saying he is ready.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task The_enemy_never_holds_a_phase_back_and_the_player_ends_it_by_being_ready()
    {
        (PlanetsTestPlayer player, long designId) = await TrainingPlayerAsync();
        long battleId = (await CommandAsync(player, TrainingStartRoute, Setup(designId, TrainingShips))).GetProperty("battle_id").GetInt64();

        JsonElement afterReady = await CommandAsync(player, ReadyRoute, new { battle_id = battleId, ready = true });

        Assert.Equal(BattlePhases.Orders, afterReady.GetProperty("phase").GetString());
    }

    /// <summary>A repeat makes the same enemy from the same seed, and a new start replaces the old session: a player has one.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task A_repeat_makes_the_same_enemy_and_a_player_has_one_session()
    {
        (PlanetsTestPlayer player, long designId) = await TrainingPlayerAsync();
        long first = (await CommandAsync(player, TrainingStartRoute, Setup(designId, TrainingShips))).GetProperty("battle_id").GetInt64();
        string enemyFirst = await EnemyShapeAsync(player);
        long second = (await CommandAsync(player, TrainingRepeatRoute, new { battle_id = first })).GetProperty("battle_id").GetInt64();
        string enemySecond = await EnemyShapeAsync(player);

        Assert.NotEqual(first, second);
        Assert.Equal(enemyFirst, enemySecond);
        Assert.Equal(1, await SessionCountAsync());
        Assert.Equal(0, await RowsOfBattleAsync(first));
        Assert.True(await RowsOfBattleAsync(second) > 0);
    }

    /// <summary>An abort removes every row of the training: the battle, its sides, fleets, squadrons, states and the session.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task An_abort_removes_every_row_of_the_training_battle()
    {
        (PlanetsTestPlayer player, long designId) = await TrainingPlayerAsync();
        long battleId = (await CommandAsync(player, TrainingStartRoute, Setup(designId, TrainingShips))).GetProperty("battle_id").GetInt64();

        Assert.True(await RowsOfBattleAsync(battleId) > 0);

        await CommandAsync(player, TrainingAbortRoute, new { battle_id = battleId });

        Assert.Equal(0, await RowsOfBattleAsync(battleId));
        Assert.Equal(0, await SessionCountAsync());
        Assert.Empty(await PendingAsync(CombatCycleService.PhaseEndEventType));

        using HttpResponseMessage again = await SendCommandAsync(player, TrainingAbortRoute, new { battle_id = battleId });

        Assert.Equal(CombatErrorCodes.TrainingSessionUnknown, await TestAccounts.ReadErrorAsync(again));
    }

    /// <summary>A session nobody touches is removed by the scheduler when its time of the settings is over, with every row of its battle.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task An_untouched_training_session_is_removed_by_the_scheduler_after_its_time()
    {
        (PlanetsTestPlayer player, long designId) = await TrainingPlayerAsync();
        long battleId = (await CommandAsync(player, TrainingStartRoute, Setup(designId, TrainingShips))).GetProperty("battle_id").GetInt64();
        DateTimeOffset expires = await ExpiresAtAsync(player);

        Assert.True(await RowsOfBattleAsync(battleId) > 0);

        // The battle goes on while its phases come: every phase moves the end of the session.
        await RunUntilAsync((await BattleAsync(battleId)).PhaseEndsAt);
        Assert.True(await ExpiresAtAsync(player) > expires);

        int guard = 0;

        while ((await BattleAsync(battleId)).State == BattleStates.Active && guard++ < RunLimit)
        {
            await RunUntilAsync((await BattleAsync(battleId)).PhaseEndsAt);
        }

        // The session of a finished battle is kept for the player to look at, then removed.
        Assert.Equal(1, await SessionCountAsync());

        for (int round = 0; round < 3 && await SessionCountAsync() > 0; round++)
        {
            await RunUntilAsync((await ExpiresAtAsync(player)).AddSeconds(1));
        }

        Assert.Equal(0, await SessionCountAsync());
        Assert.Equal(0, await RowsOfBattleAsync(battleId));
    }

    /// <summary>A side may take a thousand ships: the limit is the setting, and the battle starts and is read like a small one.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task A_training_side_may_take_a_thousand_ships()
    {
        (PlanetsTestPlayer player, long designId) = await TrainingPlayerAsync();
        const int thousand = 1000;

        long battleId = (await CommandAsync(player, TrainingStartRoute, Setup(designId, thousand))).GetProperty("battle_id").GetInt64();
        JsonElement view = await ReadBattleAsync(player, battleId);

        Assert.Equal(thousand, view.GetProperty("my_squadrons").EnumerateArray().Sum(squadron => squadron.GetProperty("ships").GetArrayLength()));
        Assert.Equal(thousand, await ShipStatesOfSideAsync(battleId, ownSide: false));
    }

    /// <summary>A carrier with drones in the hold of the training fleet fights a whole battle without the engine failing on the drones.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task A_training_carrier_with_drones_fights_a_whole_battle()
    {
        await ResetAsync();

        using (IServiceScope setup = _factory.Services.CreateScope())
        {
            await AetherisTestFactory.SetParameterAsync(setup.ServiceProvider, CombatConfigKeys.MaxCycles, "4");
            await AetherisTestFactory.SetParameterAsync(setup.ServiceProvider, CombatConfigKeys.OrderIntervalSeconds, "0");
        }

        PlanetsTestPlayer player = await FoundAsync();
        Ship carrier = await FleetOfHullAsync(player, CarrierHullCode, StrikeDroneCode, DroneCount, [(DriveCode, 1), (RadarCode, 1), (WeaponCode, 1)]);
        long designId;

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            designId = await scope.ServiceProvider.GetRequiredService<FleetDbContext>().Ships.AsNoTracking()
                .Where(entry => entry.Id == carrier.ShipId)
                .Select(entry => entry.ShipDesignId)
                .SingleAsync(Token);
        }

        JsonElement overview = await ReadAsync(player, TrainingRoute);
        int droneId = overview.GetProperty("drones").EnumerateArray().First().GetProperty("part_type_id").GetInt32();
        object setup2 = new
        {
            player = new { ships = new[] { new { design_id = designId, count = 2 } }, hold = new[] { new { kind = "drone", part_type_id = droneId, quantity = DroneCount } } },
            enemy = new { mirror = true },
        };
        long battleId = (await CommandAsync(player, TrainingStartRoute, setup2)).GetProperty("battle_id").GetInt64();
        int guard = 0;

        // The player launches the drones in every pause and says he is ready, so the drones fly through every segment.
        while ((await BattleAsync(battleId)).State == BattleStates.Active && guard++ < RunLimit)
        {
            JsonElement view = await ReadBattleAsync(player, battleId);

            if (view.GetProperty("phase").GetString() == BattlePhases.Orders)
            {
                long squadronId = view.GetProperty("my_squadrons")[0].GetProperty("id").GetInt64();

                await CommandAsync(player, OrdersRoute, new { battle_id = battleId, orders = new[] { new { squadron_id = squadronId, route = Array.Empty<object>(), drone_command = "launch", retreat = false } } });
            }

            await CommandAsync(player, ReadyRoute, new { battle_id = battleId, ready = true });
        }

        Assert.Equal(BattleStates.Finished, (await BattleAsync(battleId)).State);
    }

    /// <summary>The enemy has nobody to command it, so it orders itself to go for the nearest ship of the player; the player, who gave no order, has none.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task The_training_enemy_orders_itself_to_go_for_the_player()
    {
        (PlanetsTestPlayer player, long designId) = await TrainingPlayerAsync();
        long battleId = (await CommandAsync(player, TrainingStartRoute, Setup(designId, TrainingShips))).GetProperty("battle_id").GetInt64();

        // The deployment ends, and the player gives no order in the pause: only the enemy acts.
        await CommandAsync(player, ReadyRoute, new { battle_id = battleId, ready = true });
        await CommandAsync(player, ReadyRoute, new { battle_id = battleId, ready = true });

        List<CombatOrderEntity> orders = await OrdersAsync(battleId, 0);

        Assert.NotEmpty(orders);
        Assert.All(orders, order => Assert.NotEqual(player.Account.UserId, order.PlayerId));

        using IServiceScope scope = _factory.Services.CreateScope();
        Aetheris.Combat.Engine.BattleState start = (await scope.ServiceProvider.GetRequiredService<BattleStateStore>().ReadAsync(battleId, 0, Token))!;
        long ownSideId = await scope.ServiceProvider.GetRequiredService<CombatDbContext>().CombatFleets.AsNoTracking()
            .Where(entry => entry.BattleId == battleId && !entry.PlayerId.StartsWith(TrainingIds.EnemyPlayerPrefix))
            .Select(entry => entry.SideId)
            .SingleAsync(Token);
        HashSet<(double X, double Y)> playerPlaces = [.. start.Ships.Where(ship => ship.SideId == ownSideId).Select(ship => (ship.Position.X, ship.Position.Y))];

        foreach (CombatOrderEntity order in orders)
        {
            JsonElement route = JsonDocument.Parse(order.OrderJson).RootElement.GetProperty("route");

            Assert.Equal(1, route.GetArrayLength());
            Assert.Contains((route[0].GetProperty("x").GetDouble(), route[0].GetProperty("y").GetDouble()), playerPlaces);
        }
    }

    /// <summary>The state a segment hands over keeps the push of the drives and the mass of the ship, so a ship that moved in the first cycle moves in the next ones too.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task A_training_ship_with_a_drive_and_a_reactor_keeps_moving_in_every_cycle()
    {
        await ResetAsync();

        using (IServiceScope setup = _factory.Services.CreateScope())
        {
            await AetherisTestFactory.SetParameterAsync(setup.ServiceProvider, CombatConfigKeys.MaxCycles, "5");
            await AetherisTestFactory.SetParameterAsync(setup.ServiceProvider, CombatConfigKeys.OrderIntervalSeconds, "0");
        }

        PlanetsTestPlayer player = await FoundAsync();
        Ship ship = await FleetAsync(player, (DriveCode, 1), (ReactorCode, 1), (RadarCode, 1), (WeaponCode, 1));
        long designId;

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            designId = await scope.ServiceProvider.GetRequiredService<FleetDbContext>().Ships.AsNoTracking()
                .Where(entry => entry.Id == ship.ShipId)
                .Select(entry => entry.ShipDesignId)
                .SingleAsync(Token);
        }

        long battleId = (await CommandAsync(player, TrainingStartRoute, Setup(designId, 1))).GetProperty("battle_id").GetInt64();

        for (int round = 0; round < 12 && (await BattleAsync(battleId)).State == BattleStates.Active; round++)
        {
            await CommandAsync(player, ReadyRoute, new { battle_id = battleId, ready = true });
        }

        using IServiceScope read = _factory.Services.CreateScope();
        BattleStateStore states = read.ServiceProvider.GetRequiredService<BattleStateStore>();
        long ownSideId = await read.ServiceProvider.GetRequiredService<CombatDbContext>().CombatFleets.AsNoTracking()
            .Where(entry => entry.BattleId == battleId && !entry.PlayerId.StartsWith(TrainingIds.EnemyPlayerPrefix))
            .Select(entry => entry.SideId)
            .SingleAsync(Token);
        List<(double X, double Y)> places = [];

        for (int cycle = 0; cycle <= (await BattleAsync(battleId)).Cycle; cycle++)
        {
            Aetheris.Combat.Engine.BattleState state = (await states.ReadAsync(battleId, cycle, Token))!;
            Aetheris.Combat.Engine.ShipState enemy = state.Ships.Single(ship => ship.SideId != ownSideId);

            places.Add((enemy.Position.X, enemy.Position.Y));
        }

        // The enemy is on its way in every cycle until it arrives or the battle ends: its place changes from cycle to cycle.
        Assert.True(places.Count >= 4);

        for (int cycle = 1; cycle < 4; cycle++)
        {
            Assert.NotEqual(places[cycle - 1], places[cycle]);
        }
    }

    private async Task<int> ShipStatesOfSideAsync(long battleId, bool ownSide)
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        CombatDbContext context = scope.ServiceProvider.GetRequiredService<CombatDbContext>();
        long ownSideId = await context.CombatFleets.AsNoTracking()
            .Where(entry => entry.BattleId == battleId && !entry.PlayerId.StartsWith(TrainingIds.EnemyPlayerPrefix))
            .Select(entry => entry.SideId)
            .SingleAsync(Token);
        Aetheris.Combat.Engine.BattleState state = (await scope.ServiceProvider.GetRequiredService<BattleStateStore>().ReadAsync(battleId, 0, Token))!;

        return state.Ships.Count(ship => (ship.SideId == ownSideId) == ownSide);
    }

    private async Task<DateTimeOffset> ExpiresAtAsync(PlanetsTestPlayer player)
    {
        using IServiceScope scope = _factory.Services.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<CombatDbContext>().TrainingSessions.AsNoTracking()
            .Where(entry => entry.PlayerId == player.Account.UserId)
            .Select(entry => entry.ExpiresAt)
            .SingleAsync(Token);
    }

    private async Task<(PlanetsTestPlayer Player, long DesignId)> TrainingPlayerAsync()
    {
        await ResetAsync();

        using (IServiceScope setup = _factory.Services.CreateScope())
        {
            await AetherisTestFactory.SetParameterAsync(setup.ServiceProvider, CombatConfigKeys.MaxCycles, "3");
            await AetherisTestFactory.SetParameterAsync(setup.ServiceProvider, CombatConfigKeys.OrderIntervalSeconds, "0");
        }

        PlanetsTestPlayer player = await FoundAsync();
        Ship ship = await FleetAsync(player, (DriveCode, 1), (RadarCode, 1), (WeaponCode, 1));
        using IServiceScope scope = _factory.Services.CreateScope();
        long designId = await scope.ServiceProvider.GetRequiredService<FleetDbContext>().Ships.AsNoTracking()
            .Where(entry => entry.Id == ship.ShipId)
            .Select(entry => entry.ShipDesignId)
            .SingleAsync(Token);

        return (player, designId);
    }

    private static object Setup(long designId, int count) => new
    {
        player = new { ships = new[] { new { design_id = designId, count } } },
        enemy = new { mirror = true },
    };

    private async Task<JsonElement> ReadAsync(PlanetsTestPlayer player, string route)
    {
        using HttpResponseMessage response = await player.Client.GetAsync(route, Token);
        string text = await response.Content.ReadAsStringAsync(Token);

        Assert.True(response.StatusCode == HttpStatusCode.OK, text);

        return JsonDocument.Parse(text).RootElement.Clone();
    }

    private async Task EnsureMailAsync()
    {
        using IServiceScope setup = _factory.Services.CreateScope();

        await setup.ServiceProvider.GetRequiredService<Aetheris.Mail.Services.MailBootstrapService>().EnsureAsync(Token);
    }

    private async Task<(int Fleets, int Ships)> FleetRowCountsAsync()
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        FleetDbContext context = scope.ServiceProvider.GetRequiredService<FleetDbContext>();

        return (await context.Fleets.CountAsync(Token), await context.Ships.CountAsync(Token));
    }

    private async Task<int> ReportLettersAsync()
    {
        using IServiceScope scope = _factory.Services.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<Aetheris.Mail.Data.MailDbContext>().MailMessages
            .CountAsync(entry => entry.SystemKindCode == ReportKind, Token);
    }

    private async Task<string> RealFleetStateAsync(long designId)
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        FleetDbContext context = scope.ServiceProvider.GetRequiredService<FleetDbContext>();
        List<string> rows = await context.Ships.AsNoTracking()
            .Where(entry => entry.ShipDesignId == designId)
            .OrderBy(entry => entry.Id)
            .Select(entry => entry.Id + ":" + entry.HullPoints + ":" + entry.ArmorPoints)
            .ToListAsync(Token);

        return string.Join('|', rows);
    }

    private async Task<List<CombatFleetEntity>> TrainingFleetsAsync(long battleId)
    {
        using IServiceScope scope = _factory.Services.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<CombatDbContext>().CombatFleets.AsNoTracking()
            .Where(entry => entry.BattleId == battleId)
            .ToListAsync(Token);
    }

    private async Task<int> SessionCountAsync()
    {
        using IServiceScope scope = _factory.Services.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<CombatDbContext>().TrainingSessions.CountAsync(Token);
    }

    /// <summary>
    /// Counts the rows of a battle in the tables that belong to it; a battle that is gone has none.
    /// </summary>
    private async Task<int> RowsOfBattleAsync(long battleId)
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        CombatDbContext context = scope.ServiceProvider.GetRequiredService<CombatDbContext>();

        return await context.Battles.CountAsync(entry => entry.Id == battleId, Token)
            + await context.Sides.CountAsync(entry => entry.BattleId == battleId, Token)
            + await context.CombatFleets.CountAsync(entry => entry.BattleId == battleId, Token)
            + await context.Squadrons.CountAsync(entry => entry.BattleId == battleId, Token)
            + await context.States.CountAsync(entry => entry.BattleId == battleId, Token);
    }

    /// <summary>
    /// The shape of the enemy of the session without its identifiers, which differ from session to session: the squadrons of every formation
    /// with their behavior, rule of the targets, place and number of ships, and the stock of the hold.
    /// </summary>
    private async Task<string> EnemyShapeAsync(PlanetsTestPlayer player)
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        CombatTrainingSessionEntity session = await scope.ServiceProvider.GetRequiredService<CombatDbContext>().TrainingSessions.AsNoTracking()
            .SingleAsync(entry => entry.PlayerId == player.Account.UserId, Token);
        TrainingSnapshot snapshot = JsonSerializer.Deserialize<TrainingSnapshot>(session.SnapshotJson, TrainingJson.Options)!;
        TrainingFleetData enemy = snapshot.Fleets[1];
        IEnumerable<string> formations = enemy.Formations.Select(formation =>
            formation.IsDefault + ":" + string.Join(
                ';',
                formation.Squadrons.Select(squadron => $"{squadron.BehaviorCode},{squadron.TargetRuleCode},{squadron.DeployX},{squadron.DeployY},{squadron.ShipIds.Count}")));
        string hold = string.Join(',', enemy.Hold.Parts.Select(part => $"{part.PartTypeId}={part.Quantity}"));

        return string.Join('|', formations) + "#" + hold;
    }
}
