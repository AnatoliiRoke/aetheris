using System.Text.Json;
using Aetheris.Combat.Data.Entities;
using Aetheris.Economy.Data;
using Aetheris.Fleet;
using Aetheris.Fleet.Api;
using Aetheris.Fleet.Data;
using Aetheris.Fleet.Data.Entities;
using Aetheris.Mail.Data;
using Aetheris.Mail.Data.Entities;
using Aetheris.Production;
using Aetheris.Tests.Planets;
using Aetheris.World;
using Aetheris.World.Api;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Aetheris.Tests.Fleet;

/// <summary>
/// What a battle leaves in the fleets and in the mail (task 00066): the ships that are lost, the ships that are
/// damaged, the holds, the debris and the report.
/// </summary>
public sealed partial class BattleStartTests
{
    private const string ReportKind = "combat_report";
    private const int ResourceCount = 2;

    private async Task<BattleConsequences> ApplyResultAsync(BattleResult result)
    {
        using IServiceScope scope = _factory.Services.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<IFleetModule>().ApplyBattleResultAsync(result, Token);
    }

    private async Task<long[]> ShipsOfFleetAsync(long fleetId)
    {
        using IServiceScope scope = _factory.Services.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<FleetDbContext>().FleetShips.AsNoTracking()
            .Where(entry => entry.FleetId == fleetId)
            .OrderBy(entry => entry.Position)
            .Select(entry => entry.ShipId)
            .ToArrayAsync(Token);
    }

    /// <summary>
    /// A destroyed ship is gone with its crew and the population of the body stays as it was; a fleet that loses every
    /// ship is gone with them, and the report of the player names both.
    /// </summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task A_destroyed_ship_leaves_with_its_crew_and_the_fleet_goes_with_its_last_ship()
    {
        await ResetAsync();
        using PlanetsTestPlayer player = await FoundAsync();
        Ship ship = await FleetAsync(player, (DriveCode, 1), (RadarCode, 1));
        long populationBefore = await PopulationAsync(player.PlanetId);

        BattleConsequences consequences = await ApplyResultAsync(
            new BattleResult(0, [ship.FleetId], [new BattleShipResult(ship.ShipId, true, 0, 100, 0, 0, [])], [], [], []));

        using IServiceScope scope = _factory.Services.CreateScope();
        FleetDbContext database = scope.ServiceProvider.GetRequiredService<FleetDbContext>();
        BattlePlayerConsequences mine = Assert.Single(consequences.Players);

        Assert.False(await database.Ships.AnyAsync(entry => entry.Id == ship.ShipId, Token));
        Assert.False(await database.Fleets.AnyAsync(entry => entry.Id == ship.FleetId, Token));
        Assert.Equal(populationBefore, await PopulationAsync(player.PlanetId));
        BattleLossLine loss = Assert.Single(mine.Losses);
        Assert.Equal(1, loss.Count);
        Assert.Equal(CrewSize, loss.Crew);
        Assert.Equal(ship.FleetId, Assert.Single(mine.FleetsLost));
    }

    private async Task<long> PopulationAsync(long planetId)
    {
        using IServiceScope scope = _factory.Services.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<EconomyDbContext>().PlanetPopulations.AsNoTracking()
            .Where(entry => entry.PlanetId == planetId)
            .Select(entry => entry.Amount)
            .SingleAsync(Token);
    }

    /// <summary>
    /// A damaged ship keeps what is left of its hull and of every part. A stack whose copies end in different
    /// conditions keeps its row for the first copy and gets a row for the others.
    /// </summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task A_damaged_ship_keeps_its_hull_and_the_condition_of_its_parts()
    {
        await ResetAsync();
        using PlanetsTestPlayer player = await FoundAsync();
        Ship ship = await FleetAsync(player, (DriveCode, 2), (RadarCode, 1));
        List<ShipModuleEntity> rows;

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            rows = await scope.ServiceProvider.GetRequiredService<FleetDbContext>().ShipModules.AsNoTracking()
                .Where(entry => entry.ShipId == ship.ShipId && !entry.IsHull)
                .ToListAsync(Token);
        }

        ShipModuleEntity drive = rows.Single(entry => entry.Quantity == 2);
        ShipModuleEntity radar = rows.Single(entry => entry.Quantity == 1);

        BattleConsequences consequences = await ApplyResultAsync(
            new BattleResult(
                0,
                [ship.FleetId],
                [new BattleShipResult(ship.ShipId, false, 600, 1000, 0, 0, [new BattleStackResult(drive.Id, [100, 0]), new BattleStackResult(radar.Id, [55])])],
                [],
                [],
                []));

        using IServiceScope after = _factory.Services.CreateScope();
        ShipEntity kept = await after.ServiceProvider.GetRequiredService<FleetDbContext>().Ships.AsNoTracking()
            .Include(entry => entry.ModuleIds)
            .SingleAsync(entry => entry.Id == ship.ShipId, Token);
        List<ShipModuleEntity> drives = [.. kept.ModuleIds.Where(entry => entry.PartTypeId == drive.PartTypeId)];

        Assert.Equal(600d, kept.HullPoints);
        Assert.Null(kept.ArmorPoints);
        Assert.Equal(2, drives.Count);
        Assert.Equal(IntactCondition, drives.Single(entry => entry.Id == drive.Id).ConditionPercent);
        ShipModuleEntity lost = drives.Single(entry => entry.Id != drive.Id);
        Assert.Equal(0, lost.ConditionPercent);
        Assert.Equal(ShipModuleConditions.Destroyed, lost.ConditionCode);
        Assert.Equal(1, lost.Quantity);
        ShipModuleEntity worn = kept.ModuleIds.Single(entry => entry.Id == radar.Id);
        Assert.Equal(55, worn.ConditionPercent);
        Assert.Equal(ShipModuleConditions.Damaged, worn.ConditionCode);
        BattleDamagedShip damaged = Assert.Single(Assert.Single(consequences.Players).Damaged);
        Assert.Equal(60, damaged.HullPercent);
        Assert.Equal(1, damaged.ModulesDestroyed);
    }

    /// <summary>
    /// After a battle the stock the surviving ships carry is written again from what they hold: what a destroyed
    /// ship carried is gone, and what is left keeps the mark of the stock.
    /// </summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task The_holds_after_a_battle_keep_what_survived_with_the_mark_it_had()
    {
        await ResetAsync();
        using PlanetsTestPlayer player = await FoundAsync();
        Ship ship = await FleetAsync(player, (DriveCode, 1), (RadarCode, 1));
        await AddShipsAsync(ship, 1);
        long[] ships = await ShipsOfFleetAsync(ship.FleetId);
        int roundId;

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            roundId = (await scope.ServiceProvider.GetRequiredService<IProductionModule>().FindPartIdsByFileCodeAsync([StrikeDroneCode], Token))[StrikeDroneCode];
            FleetDbContext database = scope.ServiceProvider.GetRequiredService<FleetDbContext>();
            DateTimeOffset now = DateTimeOffset.UtcNow;

            database.ShipPartCargos.Add(new ShipPartCargoEntity { ShipId = ships[0], PartTypeId = roundId, MarkLevel = 2, Quantity = 6, UpdatedAt = now });
            database.ShipPartCargos.Add(new ShipPartCargoEntity { ShipId = ships[1], PartTypeId = roundId, MarkLevel = 1, Quantity = 4, UpdatedAt = now });
            await database.SaveChangesAsync(Token);
        }

        await ApplyResultAsync(
            new BattleResult(
                0,
                [ship.FleetId],
                [new BattleShipResult(ships[0], false, 100, 100, 0, 0, []), new BattleShipResult(ships[1], true, 0, 100, 0, 0, [])],
                [roundId],
                [new BattleHoldResult(ships[0], roundId, 3)],
                []));

        using IServiceScope after = _factory.Services.CreateScope();
        List<ShipPartCargoEntity> rows = await after.ServiceProvider.GetRequiredService<FleetDbContext>().ShipPartCargos.AsNoTracking()
            .Where(entry => entry.PartTypeId == roundId)
            .ToListAsync(Token);
        ShipPartCargoEntity kept = Assert.Single(rows);

        Assert.Equal(ships[0], kept.ShipId);
        Assert.Equal(3, kept.Quantity);
        Assert.Equal(2, kept.MarkLevel);
    }

    /// <summary>
    /// The debris a collector picked up becomes the resources the assembly of the destroyed ship paid, in the shares of
    /// that payment, and goes into the hold of the collector and into the cargo of its fleet.
    /// </summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task The_debris_a_collector_took_goes_into_its_hold_by_the_shares_of_the_assembly_cost()
    {
        await ResetAsync();
        using PlanetsTestPlayer player = await FoundAsync();
        Ship ship = await FleetOfHullAsync(player, CarrierHullCode, null, 0, [(DriveCode, 1), (RadarCode, 1)]);
        await AddShipsAsync(ship, 1);
        long[] ships = await ShipsOfFleetAsync(ship.FleetId);
        int[] resources;

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            ResourceCatalog catalog = await scope.ServiceProvider.GetRequiredService<IWorldModule>().GetResourceCatalogAsync(Token);

            resources = [.. catalog.Resources.Where(resource => resource.Weight > 0m).OrderBy(resource => resource.Id).Select(resource => resource.Id).Take(ResourceCount)];
            FleetDbContext database = scope.ServiceProvider.GetRequiredService<FleetDbContext>();

            database.ShipCosts.Add(new ShipCostEntity { ShipId = ships[1], ResourceTypeId = resources[0], Amount = 10 });
            database.ShipCosts.Add(new ShipCostEntity { ShipId = ships[1], ResourceTypeId = resources[1], Amount = 30 });
            await database.SaveChangesAsync(Token);
        }

        BattleConsequences consequences = await ApplyResultAsync(
            new BattleResult(
                0,
                [ship.FleetId],
                [new BattleShipResult(ships[0], false, 100, 100, 0, 0, []), new BattleShipResult(ships[1], true, 0, 100, 0, 0, [])],
                [],
                [],
                [new BattleSalvageResult(ships[0], ships[1], 4)]));

        using IServiceScope after = _factory.Services.CreateScope();
        FleetDbContext fleets = after.ServiceProvider.GetRequiredService<FleetDbContext>();
        Dictionary<int, long> carried = await fleets.ShipCargos.AsNoTracking()
            .Where(entry => entry.ShipId == ships[0])
            .ToDictionaryAsync(entry => entry.ResourceId, entry => entry.Amount, Token);
        Dictionary<int, long> fleetCargo = await fleets.FleetCargos.AsNoTracking()
            .Where(entry => entry.FleetId == ship.FleetId)
            .ToDictionaryAsync(entry => entry.ResourceId, entry => entry.Amount, Token);

        Assert.Equal(1L, carried[resources[0]]);
        Assert.Equal(3L, carried[resources[1]]);
        Assert.Equal(carried, fleetCargo);
        Assert.Equal(
            [(resources[0], 1L), (resources[1], 3L)],
            Assert.Single(consequences.Players).Debris.OrderBy(line => line.ResourceTypeId).Select(line => (line.ResourceTypeId, line.Amount)).ToArray());
    }

    /// <summary>
    /// A battle that ends writes a report to every player in it. The letter names the result, the role and the cycles, and
    /// it names no ship of the other side that the player did not see.
    /// </summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task A_battle_that_ends_writes_a_report_to_both_sides_and_names_no_unseen_enemy()
    {
        (long battleId, Ship attacker, Ship defender) = await OpenBattleAsync(maxCycles: 2);

        using (IServiceScope setup = _factory.Services.CreateScope())
        {
            await setup.ServiceProvider.GetRequiredService<Aetheris.Mail.Services.MailBootstrapService>().EnsureAsync(Token);
        }

        int guard = 0;

        while ((await BattleAsync(battleId)).State == BattleStates.Active && guard++ < RunLimit)
        {
            await RunUntilAsync((await BattleAsync(battleId)).PhaseEndsAt);
        }

        Assert.Equal(BattleStates.Finished, (await BattleAsync(battleId)).State);

        using IServiceScope scope = _factory.Services.CreateScope();
        MailDbContext mail = scope.ServiceProvider.GetRequiredService<MailDbContext>();
        List<MailMessageEntity> letters = await mail.MailMessages.AsNoTracking()
            .Where(entry => entry.SystemKindCode == ReportKind)
            .ToListAsync(Token);

        Assert.Equal(2, letters.Count);
        string[] receivers = [.. letters.Select(entry => entry.ReceiverPlayerId!).Order(StringComparer.Ordinal)];
        string[] expected = [.. new[] { attacker.Owner.Account.UserId, defender.Owner.Account.UserId }.Order(StringComparer.Ordinal)];

        Assert.Equal(expected, receivers);

        foreach (MailMessageEntity letter in letters)
        {
            Assert.Equal("mail.combat_report", letter.TextKey);

            using JsonDocument payload = JsonDocument.Parse(letter.TextParameters!);
            JsonElement root = payload.RootElement;

            Assert.Equal(battleId, root.GetProperty("battle_id").GetInt64());
            Assert.Contains(root.GetProperty("result").GetString(), new[] { "victory", "defeat", "draw" });
            Assert.True(root.TryGetProperty("losses", out _));
            Assert.True(root.TryGetProperty("damaged", out _));
            Assert.True(root.TryGetProperty("debris", out _));

            foreach (JsonElement enemy in root.GetProperty("enemy_losses").EnumerateArray())
            {
                Assert.True(enemy.TryGetProperty("hull_group_id", out _));
                Assert.False(enemy.TryGetProperty("design_id", out _));
                Assert.True(enemy.GetProperty("seen").GetInt32() >= enemy.GetProperty("count").GetInt32());
                Assert.True(enemy.TryGetProperty("class_name_key", out _));
            }

            // The letter holds what it shows: the place, the other player by nickname and the fleets of the player by name.
            Assert.True(root.GetProperty("sector_id").GetInt32() > 0);
            Assert.DoesNotContain(letter.ReceiverPlayerId!, root.GetProperty("opponents").EnumerateArray().Select(entry => entry.GetString()));

            JsonElement ownFleet = Assert.Single(root.GetProperty("fleets").EnumerateArray());

            Assert.False(string.IsNullOrEmpty(ownFleet.GetProperty("name").GetString()));
            Assert.Equal(1, ownFleet.GetProperty("ships_before").GetInt32());
        }
    }
}
