using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Aetheris.Combat.Configuration;
using Aetheris.Fleet;
using Aetheris.Fleet.Api;
using Aetheris.Fleet.Configuration;
using Aetheris.Fleet.Data;
using Aetheris.Fleet.Data.Entities;
using Aetheris.Fleet.Services;
using Aetheris.Host.Observability;
using Aetheris.Production;
using Aetheris.Production.Configuration;
using Aetheris.Tests.Infrastructure;
using Aetheris.Tests.Planets;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Aetheris.Tests.Fleet;

/// <summary>
/// The battle formations of the fleets (task 00071): the default formation of a new fleet and of a fleet
/// that existed before, the single default, several formations with a limit, a change of the ships of
/// the fleet, the checks of a save, the copies, the guard of the version, the foreign fleet and the fleet in a battle.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class BattleFormationTests
{
    private const string Spaceport = "building_6";
    private const string HullCode = "part_h_21";
    private const string DriveCode = "part_m_1";
    private const string ReactorCode = "part_m_7";
    private const string Fleets = "/api/v1/fleet/fleets";
    private const string Save = "/api/v1/fleet/battle-formations/save";
    private const string Create = "/api/v1/fleet/battle-formations/create";
    private const string Copy = "/api/v1/fleet/battle-formations/copy-from";
    private const string Delete = "/api/v1/fleet/battle-formations/delete";
    private const string MakeDefault = "/api/v1/fleet/battle-formations/default";
    private const int SpaceportLevel = 5;
    private const int CrewSize = 7;
    private const int IntactCondition = 100;
    private const int FormationLimit = 3;
    private const int SquadronLimit = 4;
    private const int ManyShips = 20;
    private const string DroneKind = "drone";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private readonly AetherisTestFactory _factory;

    /// <summary>
    /// Initializes a new instance of the <see cref="BattleFormationTests"/> class.
    /// </summary>
    /// <param name="factory">The factory of the tests.</param>
    public BattleFormationTests(AetherisTestFactory factory)
    {
        _factory = factory;
    }

    /// <summary>A new fleet gets the default formation with one squadron that holds all its ships.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task A_new_fleet_gets_the_default_formation_with_all_its_ships()
    {
        await ResetAsync();
        using PlanetsTestPlayer player = await FoundAsync();
        long first = await ShipAsync(player, DriveCode);
        long second = await ShipAsync(player, DriveCode);
        long fleetId = await FleetAsync(player, first, second);

        JsonElement view = await ReadAsync(player, fleetId);

        Assert.Equal(FormationLimit, view.GetProperty("formation_max").GetInt32());
        Assert.Equal(SquadronLimit, view.GetProperty("squadron_max").GetInt32());
        JsonElement formation = Assert.Single(view.GetProperty("formations").EnumerateArray());
        Assert.Equal(BattleFormationService.UnnamedName, formation.GetProperty("name").GetString());
        Assert.True(formation.GetProperty("is_default").GetBoolean());
        JsonElement squadron = Assert.Single(formation.GetProperty("squadrons").EnumerateArray());
        Assert.Equal(BattleFormationService.UnnamedName, squadron.GetProperty("name").GetString());
        Assert.Equal([first, second], ShipIds(squadron));

        using IServiceScope scope = _factory.Services.CreateScope();
        Aetheris.Fleet.Abstractions.BattleReferenceCodes codes = await scope.ServiceProvider
            .GetRequiredService<Aetheris.Fleet.Abstractions.IBattleReferenceCodes>().GetAsync(Token);

        Assert.Equal(codes.DefaultBehaviorCode, squadron.GetProperty("behavior_code").GetString());
        Assert.Equal(codes.DefaultTargetRuleCode, squadron.GetProperty("target_rule_code").GetString());
    }

    /// <summary>
    /// A fleet that existed before the tables gets its formation when the server starts, and one that the start did
    /// not reach gets it on the first read.
    /// </summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task A_fleet_made_before_the_formations_gets_one_at_the_start_or_the_first_read()
    {
        await ResetAsync();
        using PlanetsTestPlayer player = await FoundAsync();
        long shipForMigration = await ShipAsync(player, DriveCode);
        long shipForRead = await ShipAsync(player, DriveCode);
        long migrated = await BareFleetAsync(player, shipForMigration, "Старий 1");

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            FleetDbContext database = scope.ServiceProvider.GetRequiredService<FleetDbContext>();
            Assert.False(await database.BattleFormations.AnyAsync(entry => entry.FleetId == migrated, Token));

            FleetBootstrapService bootstrap = scope.ServiceProvider.GetRequiredService<FleetBootstrapService>();

            // The start writes the formation of every fleet that has none.
            Assert.Equal(1, (await bootstrap.EnsureAsync(Token)).FormationsCreated);

            FleetBattleFormationEntity formation = await database.BattleFormations
                .Include(entry => entry.SquadronIds).ThenInclude(squadron => squadron.ShipIds)
                .SingleAsync(entry => entry.FleetId == migrated, Token);
            Assert.True(formation.IsDefault);
            Assert.Equal(BattleFormationService.UnnamedName, formation.Name);
            Assert.Equal(shipForMigration, Assert.Single(Assert.Single(formation.SquadronIds).ShipIds).ShipId);

            // A second start changes nothing.
            Assert.Equal(0, (await bootstrap.EnsureAsync(Token)).FormationsCreated);
            Assert.Equal(1, await database.BattleFormations.CountAsync(entry => entry.FleetId == migrated, Token));
        }

        // A fleet that appears after the start has no formation until it is read: the read makes it.
        long lazy = await BareFleetAsync(player, shipForRead, "Старий 2");
        JsonElement view = await ReadAsync(player, lazy);
        JsonElement formationOfRead = Assert.Single(view.GetProperty("formations").EnumerateArray());

        Assert.True(formationOfRead.GetProperty("is_default").GetBoolean());
        Assert.Equal([shipForRead], ShipIds(Assert.Single(formationOfRead.GetProperty("squadrons").EnumerateArray())));
    }

    /// <summary>The database refuses a second default formation, and the command moves the default.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task Exactly_one_formation_of_a_fleet_is_the_default()
    {
        await ResetAsync();
        using PlanetsTestPlayer player = await FoundAsync();
        long fleetId = await FleetAsync(player, await ShipAsync(player, DriveCode));
        JsonElement made = await CommandAsync(player, Create, new { fleet_id = fleetId, name = "Оборона" });
        long second = Formation(made, "Оборона").GetProperty("id").GetInt64();

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            FleetDbContext database = scope.ServiceProvider.GetRequiredService<FleetDbContext>();
            database.BattleFormations.Add(new FleetBattleFormationEntity { FleetId = fleetId, Name = "Друга типова", Position = 9, IsDefault = true });

            await Assert.ThrowsAsync<DbUpdateException>(() => database.SaveChangesAsync(Token));
        }

        JsonElement moved = await CommandAsync(player, MakeDefault, new { fleet_id = fleetId, formation_id = second });
        JsonElement[] formations = [.. moved.GetProperty("formations").EnumerateArray()];

        Assert.Equal(2, formations.Length);
        Assert.Single(formations, entry => entry.GetProperty("is_default").GetBoolean());
        Assert.True(Formation(moved, "Оборона").GetProperty("is_default").GetBoolean());
    }

    /// <summary>Formations are made up to the limit, copied within the fleet, and only a formation that is not the default is deleted.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task Several_formations_fit_the_limit_and_the_default_is_not_deleted()
    {
        await ResetAsync();
        using PlanetsTestPlayer player = await FoundAsync();
        long fleetId = await FleetAsync(player, await ShipAsync(player, DriveCode), await ShipAsync(player, ReactorCode));
        JsonElement view = await ReadAsync(player, fleetId);
        long defaultId = Assert.Single(view.GetProperty("formations").EnumerateArray()).GetProperty("id").GetInt64();

        JsonElement copied = await CommandAsync(player, Create, new { fleet_id = fleetId, name = "Копія", copy_from_formation_id = defaultId });
        await CommandAsync(player, Create, new { fleet_id = fleetId, name = "Нова" });

        Assert.Equal(FormationLimit, (await ReadAsync(player, fleetId)).GetProperty("formations").GetArrayLength());
        Assert.Equal(
            ShipIds(Assert.Single(Formation(copied, "Копія").GetProperty("squadrons").EnumerateArray())),
            ShipIds(Assert.Single(Formation(copied, BattleFormationService.UnnamedName).GetProperty("squadrons").EnumerateArray())));

        using HttpResponseMessage over = await SendAsync(player, Create, new { fleet_id = fleetId, name = "Зайва" });
        Assert.Equal("fleet_formation_limit", await TestAccounts.ReadErrorAsync(over));

        using HttpResponseMessage refused = await SendAsync(player, Delete, new { fleet_id = fleetId, formation_id = defaultId });
        Assert.Equal("fleet_formation_default_last", await TestAccounts.ReadErrorAsync(refused));

        long copyId = Formation(copied, "Копія").GetProperty("id").GetInt64();
        JsonElement after = await CommandAsync(player, Delete, new { fleet_id = fleetId, formation_id = copyId });

        Assert.Equal(FormationLimit - 1, after.GetProperty("formations").GetArrayLength());
    }

    /// <summary>
    /// A ship that joins or leaves the fleet is carried into every formation: it goes to the squadron with a ship
    /// of its project, and a squadron that becomes empty is deleted.
    /// </summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task A_change_of_the_ships_of_the_fleet_reaches_every_formation()
    {
        await ResetAsync();
        using PlanetsTestPlayer player = await FoundAsync();
        long driveShip = await ShipAsync(player, DriveCode);
        long reactorShip = await ShipAsync(player, ReactorCode);
        long fleetId = await FleetAsync(player, driveShip, reactorShip);
        JsonElement start = await ReadAsync(player, fleetId);
        JsonElement original = Assert.Single(start.GetProperty("formations").EnumerateArray());

        // Two squadrons: one per project. A second formation is a copy of the first.
        JsonElement two = await CommandAsync(
            player,
            Save,
            SaveBody(fleetId, original, "Основна", Squadron("Привід", [driveShip]), Squadron("Реактор", [reactorShip])));
        await CommandAsync(player, Create, new { fleet_id = fleetId, name = "Копія", copy_from_formation_id = original.GetProperty("id").GetInt64() });

        long newDrive = await ShipAsync(player, DriveCode);
        JsonElement added = await CommandAsync(player, "/api/v1/fleet/fleets/add-ships", new { fleet_id = fleetId, ship_ids = new[] { newDrive } });
        Assert.Equal(fleetId, Assert.Single(added.GetProperty("fleets").EnumerateArray(), entry => entry.GetProperty("id").GetInt64() == fleetId).GetProperty("id").GetInt64());

        foreach (JsonElement formation in (await ReadAsync(player, fleetId)).GetProperty("formations").EnumerateArray())
        {
            JsonElement[] squadrons = [.. formation.GetProperty("squadrons").EnumerateArray()];

            Assert.Equal(2, squadrons.Length);
            Assert.Equal([driveShip, newDrive], ShipIds(squadrons.Single(entry => entry.GetProperty("name").GetString() == "Привід")));
        }

        await CommandAsync(player, "/api/v1/fleet/fleets/remove-ships", new { fleet_id = fleetId, ship_ids = new[] { reactorShip } });

        foreach (JsonElement formation in (await ReadAsync(player, fleetId)).GetProperty("formations").EnumerateArray())
        {
            JsonElement squadron = Assert.Single(formation.GetProperty("squadrons").EnumerateArray());

            Assert.Equal([driveShip, newDrive], ShipIds(squadron));
        }

        Assert.NotEqual(0, two.GetProperty("formations").GetArrayLength());
    }

    /// <summary>
    /// The number of the commands that carry a new ship into the formations does not depend on the number of
    /// the ships the fleet already holds.
    /// </summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task A_new_ship_costs_the_same_queries_for_a_small_and_a_big_fleet()
    {
        await ResetAsync();
        using PlanetsTestPlayer player = await FoundAsync();
        long smallFleet = await FleetAsync(player, await ShipAsync(player, DriveCode));
        long[] manyShips = new long[ManyShips];

        for (int i = 0; i < manyShips.Length; i++)
        {
            manyShips[i] = await ShipAsync(player, DriveCode);
        }

        long bigFleet = await FleetAsync(player, manyShips, "Великий");
        await ReadAsync(player, smallFleet);
        await ReadAsync(player, bigFleet);

        int small = await AddShipCostAsync(player, smallFleet);
        int big = await AddShipCostAsync(player, bigFleet);

        Assert.True(small > 0);
        Assert.Equal(small, big);
    }

    /// <summary>Every rule of the content of a save is refused with its own code.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task A_save_that_breaks_a_rule_is_refused_with_the_code_of_the_rule()
    {
        await ResetAsync();
        using PlanetsTestPlayer player = await FoundAsync();
        long first = await ShipAsync(player, DriveCode);
        long second = await ShipAsync(player, ReactorCode);
        long foreign = await ShipAsync(player, DriveCode);
        long fleetId = await FleetAsync(player, first, second);
        JsonElement original = Assert.Single((await ReadAsync(player, fleetId)).GetProperty("formations").EnumerateArray());
        string tooLong = new('я', BattleFormationValidator.NameMaxLength + 1);
        string good = original.GetProperty("squadrons")[0].GetProperty("behavior_code").GetString()!;

        (string Case, object Squadrons, string Name, string Code)[] cases =
        [
            ("long name", new[] { Squadron("а", [first, second]) }, tooLong, "fleet_formation_invalid"),
            ("no squadrons", Array.Empty<object>(), "ф", "fleet_formation_invalid"),
            ("too many squadrons", Enumerable.Range(0, SquadronLimit + 1).Select(index => Squadron("с" + index, index == 0 ? [first, second] : [])).ToArray(), "ф", "fleet_formation_invalid"),
            ("unknown behavior", new[] { Squadron("а", [first, second], behavior: "behavior_999") }, "ф", "fleet_formation_invalid"),
            ("unknown rule", new[] { Squadron("а", [first, second], rule: "target_rule_999") }, "ф", "fleet_formation_invalid"),
            ("outside the zone", new[] { Squadron("а", [first, second], deployX: 1.5f) }, "ф", "fleet_formation_invalid"),
            ("ship of another fleet", new[] { Squadron("а", [first, second, foreign]) }, "ф", "fleet_formation_invalid"),
            ("empty squadron", new[] { Squadron("а", [first, second]), Squadron("б", []) }, "ф", "fleet_formation_invalid"),
            ("ship twice", new[] { Squadron("а", [first, second]), Squadron("б", [first]) }, "ф", "fleet_formation_ship_duplicate"),
            ("ship missing", new[] { Squadron("а", [first]) }, "ф", "fleet_formation_ship_missing"),
            ("shares over the whole", new[] { Squadron("а", [first], shares: [(DroneKind, 7, 0.7f)]), Squadron("б", [second], shares: [(DroneKind, 7, 0.4f)]) }, "ф", "fleet_formation_share_over"),
            ("unknown kind of share", new[] { Squadron("а", [first, second], shares: [("unknown_kind", 7, 0.1f)]) }, "ф", "fleet_formation_invalid"),
        ];

        foreach ((string label, object squadrons, string name, string code) in cases)
        {
            using HttpResponseMessage refused = await SendAsync(
                player,
                Save,
                new
                {
                    fleet_id = fleetId,
                    formation_id = original.GetProperty("id").GetInt64(),
                    expected_version = original.GetProperty("version").GetInt32(),
                    name,
                    squadrons,
                });

            Assert.True(code == await TestAccounts.ReadErrorAsync(refused), label);
        }

        Assert.NotNull(good);
    }

    /// <summary>
    /// A formation and a squadron may be saved without a name (the client shows the text of the language of the
    /// player for it), and a formation that is made new must have one.
    /// </summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task A_saved_formation_may_stay_unnamed_and_a_new_one_may_not()
    {
        await ResetAsync();
        using PlanetsTestPlayer player = await FoundAsync();
        long first = await ShipAsync(player, DriveCode);
        long fleetId = await FleetAsync(player, first);
        JsonElement original = Assert.Single((await ReadAsync(player, fleetId)).GetProperty("formations").EnumerateArray());

        JsonElement saved = await CommandAsync(player, Save, SaveBody(fleetId, original, " ", Squadron(" ", [first])));

        JsonElement formation = Assert.Single(saved.GetProperty("formations").EnumerateArray());
        Assert.Equal(string.Empty, formation.GetProperty("name").GetString());
        Assert.Equal(string.Empty, Assert.Single(formation.GetProperty("squadrons").EnumerateArray()).GetProperty("name").GetString());

        using HttpResponseMessage refused = await SendAsync(player, Create, new { fleet_id = fleetId, name = " " });

        Assert.Equal("fleet_formation_invalid", await TestAccounts.ReadErrorAsync(refused));
    }

    /// <summary>A save writes the new content and raises the version, and a save with the old version is a conflict.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task A_save_with_a_stale_version_is_a_conflict()
    {
        await ResetAsync();
        using PlanetsTestPlayer player = await FoundAsync();
        long first = await ShipAsync(player, DriveCode);
        long second = await ShipAsync(player, ReactorCode);
        long fleetId = await FleetAsync(player, first, second);
        JsonElement original = Assert.Single((await ReadAsync(player, fleetId)).GetProperty("formations").EnumerateArray());

        JsonElement saved = await CommandAsync(
            player,
            Save,
            SaveBody(
                fleetId,
                original,
                "Штурм",
                Squadron("Перша", [first], shares: [(DroneKind, 7, 0.5f)]),
                Squadron("Друга", [second], deployX: 0.2f, deployY: 0.8f)));
        JsonElement formation = Formation(saved, "Штурм");

        Assert.Equal(original.GetProperty("version").GetInt32() + 1, formation.GetProperty("version").GetInt32());
        JsonElement[] squadrons = [.. formation.GetProperty("squadrons").EnumerateArray()];
        Assert.Equal(["Перша", "Друга"], squadrons.Select(entry => entry.GetProperty("name").GetString()));
        Assert.Equal(0.5f, squadrons[0].GetProperty("hold_shares")[0].GetProperty("share").GetSingle());
        Assert.Equal(0.8f, squadrons[1].GetProperty("deploy_y").GetSingle());

        using HttpResponseMessage stale = await SendAsync(
            player,
            Save,
            SaveBody(fleetId, original, "Давній", Squadron("а", [first, second])));

        Assert.Equal("fleet_formation_conflict", await TestAccounts.ReadErrorAsync(stale));
    }

    /// <summary>A formation of another fleet is copied by the projects of the ships.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task A_formation_of_another_fleet_is_copied_by_the_projects_of_the_ships()
    {
        await ResetAsync();
        using PlanetsTestPlayer player = await FoundAsync();
        long sourceDrive = await ShipAsync(player, DriveCode);
        long sourceReactor = await ShipAsync(player, ReactorCode);
        long sourceFleet = await FleetAsync(player, sourceDrive, sourceReactor, "Зразок");
        JsonElement source = Assert.Single((await ReadAsync(player, sourceFleet)).GetProperty("formations").EnumerateArray());
        await CommandAsync(player, Save, SaveBody(sourceFleet, source, "Зразок", Squadron("Привід", [sourceDrive]), Squadron("Реактор", [sourceReactor])));
        long sourceFormation = (await ReadAsync(player, sourceFleet)).GetProperty("formations")[0].GetProperty("id").GetInt64();

        long targetReactor = await ShipAsync(player, ReactorCode);
        long targetDrive = await ShipAsync(player, DriveCode);
        long strange = await ShipAsync(player, DriveCode, ReactorCode);
        long targetFleet = await FleetAsync(player, targetReactor, targetDrive, strange, "Приймач");

        JsonElement copied = await CommandAsync(
            player,
            Copy,
            new { fleet_id = targetFleet, source_fleet_id = sourceFleet, source_formation_id = sourceFormation, name = "Перенесена" });
        JsonElement[] squadrons = [.. Formation(copied, "Перенесена").GetProperty("squadrons").EnumerateArray()];

        Assert.Equal(2, squadrons.Length);
        Assert.Contains(targetDrive, ShipIds(squadrons.Single(entry => entry.GetProperty("name").GetString() == "Привід")));
        Assert.Contains(targetReactor, ShipIds(squadrons.Single(entry => entry.GetProperty("name").GetString() == "Реактор")));
        Assert.Contains(strange, ShipIds(squadrons[0]));
        Assert.Equal(3, squadrons.Sum(entry => ShipIds(entry).Length));
    }

    /// <summary>A fleet of another player is not seen or changed.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task A_fleet_of_another_player_is_refused()
    {
        await ResetAsync();
        using PlanetsTestPlayer owner = await FoundAsync();
        using PlanetsTestPlayer stranger = await FoundAsync();
        long fleetId = await FleetAsync(owner, await ShipAsync(owner, DriveCode));
        JsonElement original = Assert.Single((await ReadAsync(owner, fleetId)).GetProperty("formations").EnumerateArray());

        using HttpResponseMessage read = await stranger.Client.GetAsync($"/api/v1/fleet/fleets/{fleetId}/formations", Token);
        using HttpResponseMessage create = await SendAsync(stranger, Create, new { fleet_id = fleetId, name = "Чужа" });
        using HttpResponseMessage save = await SendAsync(stranger, Save, SaveBody(fleetId, original, "Чужа", Squadron("а", [])));

        Assert.Equal("fleet_fleet_unknown", await TestAccounts.ReadErrorAsync(read));
        Assert.Equal("fleet_fleet_unknown", await TestAccounts.ReadErrorAsync(create));
        Assert.Equal("fleet_fleet_unknown", await TestAccounts.ReadErrorAsync(save));
    }

    /// <summary>A fleet in a battle cannot change its formations, but the formations can be read.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task A_fleet_in_a_battle_cannot_change_its_formations()
    {
        await ResetAsync();
        using PlanetsTestPlayer player = await FoundAsync();
        long fleetId = await FleetAsync(player, await ShipAsync(player, DriveCode));
        JsonElement original = Assert.Single((await ReadAsync(player, fleetId)).GetProperty("formations").EnumerateArray());

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            FleetDbContext database = scope.ServiceProvider.GetRequiredService<FleetDbContext>();
            FleetEntity fleet = await database.Fleets.SingleAsync(entry => entry.Id == fleetId, Token);
            fleet.StateCode = FleetStates.InCombat;
            await database.SaveChangesAsync(Token);
        }

        using HttpResponseMessage create = await SendAsync(player, Create, new { fleet_id = fleetId, name = "У бою" });
        using HttpResponseMessage save = await SendAsync(player, Save, SaveBody(fleetId, original, "У бою", Squadron("а", [])));

        Assert.Equal("fleet_in_combat", await TestAccounts.ReadErrorAsync(create));
        Assert.Equal("fleet_in_combat", await TestAccounts.ReadErrorAsync(save));
        Assert.Single((await ReadAsync(player, fleetId)).GetProperty("formations").EnumerateArray());
    }

    /// <summary>The module gives a battle every formation of a fleet in one call.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task The_module_gives_a_battle_all_the_formations_in_one_call()
    {
        await ResetAsync();
        using PlanetsTestPlayer player = await FoundAsync();
        long ship = await ShipAsync(player, DriveCode);
        long fleetId = await FleetAsync(player, ship);
        await CommandAsync(player, Create, new { fleet_id = fleetId, name = "Друга" });

        using IServiceScope scope = _factory.Services.CreateScope();
        IReadOnlyList<BattleFormationDto> formations = await scope.ServiceProvider.GetRequiredService<IFleetModule>().GetBattleFormationsAsync(fleetId, Token);

        Assert.Equal(2, formations.Count);
        Assert.Single(formations, entry => entry.IsDefault);
        Assert.All(formations, entry => Assert.Equal([ship], Assert.Single(entry.Squadrons).ShipIds));
        Assert.Empty(await scope.ServiceProvider.GetRequiredService<IFleetModule>().GetBattleFormationsAsync(long.MaxValue, Token));
    }

    /// <summary>The limits the fleet module reads are the keys the battle module seeds.</summary>
    [Fact]
    public void The_limits_use_the_keys_of_the_battle_settings()
    {
        Assert.Equal(CombatConfigKeys.FormationMax, BattleFormationService.FormationMaxKey);
        Assert.Equal(CombatConfigKeys.SquadronMax, BattleFormationService.SquadronMaxKey);
    }

    private static JsonElement Formation(JsonElement view, string name) =>
        view.GetProperty("formations").EnumerateArray().Single(entry => entry.GetProperty("name").GetString() == name);

    private static long[] ShipIds(JsonElement squadron) =>
        [.. squadron.GetProperty("ship_ids").EnumerateArray().Select(entry => entry.GetInt64())];

    private static object Squadron(
        string name,
        long[] shipIds,
        string? behavior = null,
        string? rule = null,
        float deployX = 0.5f,
        float deployY = 0.5f,
        (string Kind, int PartTypeId, float Share)[]? shares = null) => new
        {
            name,
            behavior_code = behavior ?? Default.Behavior,
            target_rule_code = rule ?? Default.Rule,
            deploy_x = deployX,
            deploy_y = deployY,
            ship_ids = shipIds,
            hold_shares = (shares ?? []).Select(share => new { kind = share.Kind, part_type_id = share.PartTypeId, share = share.Share }).ToArray(),
        };

    private static object SaveBody(long fleetId, JsonElement formation, string name, params object[] squadrons) => new
    {
        fleet_id = fleetId,
        formation_id = formation.GetProperty("id").GetInt64(),
        expected_version = formation.GetProperty("version").GetInt32(),
        name,
        squadrons,
    };

    private async Task<int> AddShipCostAsync(PlanetsTestPlayer player, long fleetId)
    {
        long ship = await ShipAsync(player, DriveCode);
        using HttpResponseMessage response = await SendAsync(player, "/api/v1/fleet/fleets/add-ships", new { fleet_id = fleetId, ship_ids = new[] { ship } });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Match count = Regex.Match(
            response.Headers.GetValues(RequestTraceMiddleware.ServerTimingHeader).Single(),
            "desc=\"(?<count>\\d+) ",
            RegexOptions.CultureInvariant);

        Assert.True(count.Success);

        return int.Parse(count.Groups["count"].Value, CultureInfo.InvariantCulture);
    }

    private async Task ResetAsync()
    {
        await PlanetsTestData.ResetAsync(_factory);

        using IServiceScope scope = _factory.Services.CreateScope();
        IServiceProvider services = scope.ServiceProvider;
        await AetherisTestFactory.SetParameterAsync(services, ProductionConfigKeys.CatalogCacheSeconds, "0");
        await AetherisTestFactory.SetParameterAsync(services, FleetConfigKeys.FleetNameMaxLength, "64");
        await AetherisTestFactory.SetParameterAsync(services, CombatConfigKeys.FormationMax, FormationLimit.ToString(CultureInfo.InvariantCulture));
        await AetherisTestFactory.SetParameterAsync(services, CombatConfigKeys.SquadronMax, SquadronLimit.ToString(CultureInfo.InvariantCulture));
        await services.GetRequiredService<IProductionModule>().EnsureAsync(Token);
        await services.GetRequiredService<IFleetModule>().EnsureAsync(Token);
        await services.GetRequiredService<Aetheris.Combat.ICombatModule>().EnsureAsync(Token);

        Aetheris.Fleet.Abstractions.BattleReferenceCodes codes = await services
            .GetRequiredService<Aetheris.Fleet.Abstractions.IBattleReferenceCodes>().GetAsync(Token);
        Default.Behavior = codes.DefaultBehaviorCode;
        Default.Rule = codes.DefaultTargetRuleCode;
    }

    private async Task<PlanetsTestPlayer> FoundAsync()
    {
        PlanetsTestPlayer player = await PlanetsTestData.FoundAsync(_factory);

        using IServiceScope scope = _factory.Services.CreateScope();
        await PlanetsTestData.SetLevelAsync(scope.ServiceProvider, player.PlanetId, Spaceport, SpaceportLevel);

        return player;
    }

    private async Task<HttpResponseMessage> SendAsync(PlanetsTestPlayer player, string route, object body) =>
        await TestAccounts.SendCommandAsync(player.Client, route, body, Guid.NewGuid().ToString("N"));

    private async Task<JsonElement> CommandAsync(PlanetsTestPlayer player, string route, object body)
    {
        using HttpResponseMessage response = await SendAsync(player, route, body);
        string text = await response.Content.ReadAsStringAsync(Token);

        Assert.True(response.StatusCode == HttpStatusCode.OK, text);

        return JsonDocument.Parse(text).RootElement.Clone();
    }

    private async Task<JsonElement> ReadAsync(PlanetsTestPlayer player, long fleetId)
    {
        using HttpResponseMessage response = await player.Client.GetAsync($"/api/v1/fleet/fleets/{fleetId}/formations", Token);
        string text = await response.Content.ReadAsStringAsync(Token);

        Assert.True(response.StatusCode == HttpStatusCode.OK, text);

        return JsonDocument.Parse(text).RootElement.Clone();
    }

    private async Task<long> ShipAsync(PlanetsTestPlayer player, params string[] moduleCodes)
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        string[] codes = [HullCode, .. moduleCodes];
        IReadOnlyDictionary<string, int> partIds = await scope.ServiceProvider
            .GetRequiredService<IProductionModule>()
            .FindPartIdsByFileCodeAsync(codes, Token);
        FleetDbContext database = scope.ServiceProvider.GetRequiredService<FleetDbContext>();
        DateTimeOffset now = DateTimeOffset.UtcNow;

        // The project is found by its modules, so two ships with the same modules share a project and
        // a ship with other modules has another one.
        string designName = "Проєкт " + string.Join('+', moduleCodes);
        ShipDesignEntity? design = await database.ShipDesigns
            .FirstOrDefaultAsync(entry => entry.OwnerPlayerId == player.Account.UserId && entry.Name == designName, Token);

        if (design is null)
        {
            design = new ShipDesignEntity
            {
                OwnerPlayerId = player.Account.UserId,
                PlanetId = player.PlanetId,
                Name = designName,
                HullPartTypeId = partIds[HullCode],
                CreatedAt = now,
                UpdatedAt = now,
            };
            database.ShipDesigns.Add(design);
            await database.SaveChangesAsync(Token);

            for (int i = 0; i < moduleCodes.Length; i++)
            {
                database.ShipDesignSlots.Add(new ShipDesignSlotEntity
                {
                    DesignId = design.Id,
                    SlotIndex = i,
                    PartTypeId = partIds[moduleCodes[i]],
                    MarkLevel = 1,
                });
            }
        }

        ShipEntity ship = new()
        {
            PlayerId = player.Account.UserId,
            PlanetId = player.PlanetId,
            ShipDesignId = design.Id,
            Crew = CrewSize,
            StateCode = ShipStates.Ready,
            CreatedAt = now,
            ModuleIds =
            [
                new ShipModuleEntity { PartTypeId = partIds[HullCode], MarkLevel = 1, ConditionPercent = IntactCondition, Quantity = 1, IsHull = true },
                .. moduleCodes.Select(code => new ShipModuleEntity
                {
                    PartTypeId = partIds[code],
                    MarkLevel = 1,
                    ConditionPercent = IntactCondition,
                    ConditionCode = Aetheris.Fleet.Api.ShipModuleConditions.Intact,
                    Quantity = 1,
                }),
            ],
        };
        database.Ships.Add(ship);
        await database.SaveChangesAsync(Token);

        return ship.Id;
    }

    private Task<long> FleetAsync(PlanetsTestPlayer player, params long[] shipIds) => FleetAsync(player, shipIds, "Флот");

    private Task<long> FleetAsync(PlanetsTestPlayer player, long first, long second, string name) => FleetAsync(player, [first, second], name);

    private Task<long> FleetAsync(PlanetsTestPlayer player, long first, long second, long third, string name) => FleetAsync(player, [first, second, third], name);

    private async Task<long> FleetAsync(PlanetsTestPlayer player, long[] shipIds, string name)
    {
        JsonElement view = await CommandAsync(player, Fleets, new { planet_id = player.PlanetId, name, ship_ids = shipIds });

        return view.GetProperty("fleets").EnumerateArray().Single(entry => entry.GetProperty("name").GetString() == name).GetProperty("id").GetInt64();
    }

    /// <summary>A fleet written straight into the table, as a fleet of the time before the formations was.</summary>
    private async Task<long> BareFleetAsync(PlanetsTestPlayer player, long shipId, string name)
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        FleetDbContext database = scope.ServiceProvider.GetRequiredService<FleetDbContext>();
        FleetEntity fleet = new()
        {
            PlayerId = player.Account.UserId,
            Name = name,
            HomePlanetId = player.PlanetId,
            PlanetId = player.PlanetId,
            StateCode = FleetStates.Stationed,
            CreatedAt = DateTimeOffset.UtcNow,
            ShipIds = [new FleetShipEntity { ShipId = shipId, Position = 1 }],
        };
        database.Fleets.Add(fleet);
        await database.SaveChangesAsync(Token);

        return fleet.Id;
    }

    private static class Default
    {
        public static string Behavior { get; set; } = string.Empty;

        public static string Rule { get; set; } = string.Empty;
    }
}
