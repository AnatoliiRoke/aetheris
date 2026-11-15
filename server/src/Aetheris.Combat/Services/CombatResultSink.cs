using System.Text.Json;
using Aetheris.Combat.Data;
using Aetheris.Combat.Data.Entities;
using Aetheris.Combat.Engine;
using Aetheris.Core.Players;
using Aetheris.Fleet;
using Aetheris.Fleet.Api;
using Aetheris.Mail;
using Aetheris.Mail.Services;
using Aetheris.Production;
using Aetheris.Production.Api;
using Microsoft.EntityFrameworkCore;

namespace Aetheris.Combat.Services;

/// <summary>
/// What the end of a battle does to the fleets and to the players (task 00066): the state of the engine becomes the
/// state of the ships, the rounds and the drones that are left go back into the holds, the debris the collectors took
/// goes into their holds, and every player gets a report in the mail.
/// </summary>
/// <remarks>
/// The sink never touches the fleet tables: it brings the result to the fleet module through its contract and writes
/// the letters through the contract of the mail. It runs in the transaction that ends the battle, so the ships, the
/// holds and the letters appear together with the end of the battle or not at all.
/// </remarks>
public sealed class CombatResultSink : ICombatResultSink
{
    private const int FullCondition = 100;
    private const string ReportTextKey = "mail.combat_report";
    private const string ReportKind = "combat_report";
    private const string ResultVictory = "victory";
    private const string ResultDefeat = "defeat";
    private const string ResultDraw = "draw";

    private readonly CombatDbContext _dbContext;
    private readonly IFleetModule _fleets;
    private readonly IProductionModule _production;
    private readonly BattleStateStore _states;
    private readonly BattleSetupService _setup;
    private readonly IMailModule _mail;
    private readonly IPlayerDirectory _players;

    /// <summary>
    /// Initializes a new instance of the <see cref="CombatResultSink"/> class.
    /// </summary>
    /// <param name="dbContext">The combat context.</param>
    /// <param name="fleets">The fleet contract.</param>
    /// <param name="production">The production catalog.</param>
    /// <param name="states">The kept states of the battle.</param>
    /// <param name="setup">The setup of the battles: the settings.</param>
    /// <param name="mail">The mail contract.</param>
    /// <param name="players">The nicknames of the players.</param>
    public CombatResultSink(
        CombatDbContext dbContext,
        IFleetModule fleets,
        IProductionModule production,
        BattleStateStore states,
        BattleSetupService setup,
        IMailModule mail,
        IPlayerDirectory players)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(fleets);
        ArgumentNullException.ThrowIfNull(production);
        ArgumentNullException.ThrowIfNull(states);
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(mail);
        ArgumentNullException.ThrowIfNull(players);

        _dbContext = dbContext;
        _fleets = fleets;
        _production = production;
        _states = states;
        _setup = setup;
        _mail = mail;
        _players = players;
    }

    /// <inheritdoc />
    public async Task ApplyAsync(long battleId, BattleState finalState, BattleOutcome outcome, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(finalState);
        ArgumentNullException.ThrowIfNull(outcome);

        CombatBattleEntity battle = await _dbContext.Battles.AsNoTracking()
            .SingleAsync(entry => entry.Id == battleId, cancellationToken)
            .ConfigureAwait(false);
        List<CombatFleetEntity> fleets = await _dbContext.CombatFleets.AsNoTracking()
            .Where(entry => entry.BattleId == battleId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        List<CombatSideEntity> sides = await _dbContext.Sides.AsNoTracking()
            .Where(entry => entry.BattleId == battleId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        List<CombatSquadronEntity> squadrons = await _dbContext.Squadrons.AsNoTracking()
            .Where(entry => entry.BattleId == battleId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        List<CombatShipHoldEntity> assigned = await _dbContext.ShipHolds.AsNoTracking()
            .Where(entry => entry.BattleId == battleId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        ShipCatalogDto catalog = await _production.GetShipCatalogAsync(cancellationToken).ConfigureAwait(false);

        Dictionary<long, long> fleetOfShip = squadrons
            .SelectMany(squadron => squadron.ShipIds.Select(shipId => (ShipId: shipId, squadron.FleetId)))
            .GroupBy(pair => pair.ShipId)
            .ToDictionary(group => group.Key, group => group.First().FleetId);
        long[] fleetIds = [.. fleets.Select(entry => entry.FleetId).Distinct().Order()];

        // A fleet that is destroyed is deleted by the result, so its name is read before.
        IReadOnlyList<BattleFleetDto> fleetBriefs = await _fleets.GetBattleFleetsAsync(fleetIds, cancellationToken).ConfigureAwait(false);
        Dictionary<long, string> fleetNames = fleetBriefs.ToDictionary(entry => entry.FleetId, entry => entry.Name);

        (List<BattleHoldResult> holds, SortedSet<int> managed) = await HoldsAfterAsync(fleetIds, fleetOfShip, finalState, assigned, catalog, cancellationToken)
            .ConfigureAwait(false);
        List<BattleShipResult> ships = [.. finalState.Ships.OrderBy(ship => ship.ShipId).Select(ShipResultOf)];
        List<BattleSalvageResult> salvage =
        [
            .. finalState.Ships
                .OrderBy(ship => ship.ShipId)
                .SelectMany(ship => (ship.Salvage ?? []).Select(entry => new BattleSalvageResult(ship.ShipId, entry.SourceShipId, entry.Quantity))),
        ];

        BattleConsequences consequences = await _fleets
            .ApplyBattleResultAsync(new BattleResult(battleId, fleetIds, ships, managed, holds, salvage), cancellationToken)
            .ConfigureAwait(false);

        await WriteReportsAsync(battle, sides, fleets, squadrons, fleetNames, catalog, finalState, consequences, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Counts what every surviving ship carries after the battle: what is left of its rounds and drones (the drones that
    /// still fly come home), and its share of the stock the battle did not hand out at the start.
    /// </summary>
    private async Task<(List<BattleHoldResult> Holds, SortedSet<int> Managed)> HoldsAfterAsync(
        IReadOnlyList<long> fleetIds,
        IReadOnlyDictionary<long, long> fleetOfShip,
        BattleState finalState,
        IReadOnlyList<CombatShipHoldEntity> assigned,
        ShipCatalogDto catalog,
        CancellationToken cancellationToken)
    {
        List<BattleHoldResult> holds = [];
        SortedSet<int> managed = [];

        foreach (long fleetId in fleetIds)
        {
            BattleHoldDto hold = await _fleets.GetBattleHoldAsync(fleetId, cancellationToken).ConfigureAwait(false);
            (List<HoldStack> rounds, List<HoldStack> drones) = BattleSetupService.StocksOf(hold, catalog);
            List<ShipState> survivors = [.. finalState.Ships
                .Where(ship => !ship.Destroyed && fleetOfShip.TryGetValue(ship.ShipId, out long owner) && owner == fleetId)
                .OrderBy(ship => ship.ShipId)];

            foreach (HoldStack stack in rounds.Concat(drones))
            {
                managed.Add(stack.PartTypeId);
            }

            // What the battle did not hand out at the start stays in the fleet and is shared by the survivors now.
            List<HoldStack> leftRounds = LeftOver(rounds, assigned, fleetOfShip, fleetId);
            List<HoldStack> leftDrones = LeftOver(drones, assigned, fleetOfShip, fleetId);
            Dictionary<long, long> capacity = hold.Ships.ToDictionary(entry => entry.ShipId, entry => entry.Capacity);
            List<ShipHoldSpec> specs = BattleSetupService.SpecsOf(survivors, capacity);
            HashSet<long> carrierIds = [.. survivors.Where(ship => ship.IsCarrier).Select(ship => ship.ShipId)];
            List<ShipHoldSpec> carriers = [.. specs.Where(spec => carrierIds.Contains(spec.ShipId))];
            HoldSplit roundShare = specs.Count == 0 || leftRounds.Count == 0 ? new HoldSplit([]) : HoldSplitter.Split(new FleetHold(leftRounds), specs, null);
            HoldSplit droneShare = carriers.Count == 0 || leftDrones.Count == 0 ? new HoldSplit([]) : HoldSplitter.Split(new FleetHold(leftDrones), carriers, null);
            Dictionary<(long ShipId, int PartTypeId), long> shared = roundShare.Shares.Concat(droneShare.Shares)
                .SelectMany(share => share.Assignments)
                .GroupBy(assignment => (assignment.ShipId, assignment.PartTypeId))
                .ToDictionary(group => group.Key, group => group.Sum(assignment => (long)assignment.Count));

            foreach (ShipState ship in survivors)
            {
                foreach (HoldStack stack in rounds.Concat(drones))
                {
                    long left = stack.Kind == HoldKinds.Ammo
                        ? ship.Ammo.GetValueOrDefault(stack.PartTypeId)
                        : ship.HoldDrones.GetValueOrDefault(stack.PartTypeId)
                            + finalState.Drones.LongCount(drone => !drone.Destroyed && drone.CarrierShipId == ship.ShipId && drone.PartTypeId == stack.PartTypeId);
                    long quantity = left + shared.GetValueOrDefault((ship.ShipId, stack.PartTypeId));

                    if (quantity > 0)
                    {
                        holds.Add(new BattleHoldResult(ship.ShipId, stack.PartTypeId, quantity));
                    }
                }
            }
        }

        return (holds, managed);
    }

    private static List<HoldStack> LeftOver(
        IReadOnlyList<HoldStack> stacks,
        IReadOnlyList<CombatShipHoldEntity> assigned,
        IReadOnlyDictionary<long, long> fleetOfShip,
        long fleetId)
    {
        List<HoldStack> left = [];

        foreach (HoldStack stack in stacks)
        {
            long given = assigned
                .Where(row => row.PartTypeId == stack.PartTypeId && row.Kind == stack.Kind && fleetOfShip.TryGetValue(row.ShipId, out long owner) && owner == fleetId)
                .Sum(row => row.Quantity);
            long rest = stack.Count - given;

            if (rest > 0)
            {
                left.Add(stack with { Count = (int)Math.Min(int.MaxValue, rest) });
            }
        }

        return left;
    }

    private static BattleShipResult ShipResultOf(ShipState ship)
    {
        List<BattleStackResult> stacks =
        [
            .. ship.Modules
                .GroupBy(module => module.ModuleId % ShipStateBuilder.CopyStride)
                .OrderBy(group => group.Key)
                .Select(group => new BattleStackResult(
                    group.Key,
                    [.. group.OrderBy(module => module.ModuleId / ShipStateBuilder.CopyStride).Select(PercentOf)])),
        ];

        return new BattleShipResult(ship.ShipId, ship.Destroyed, ship.Hull, ship.HullMax, ship.Armor, ship.ArmorMax, stacks);
    }

    /// <summary>
    /// The condition of a part in per cent: a whole part is one hundred, a part that is alive is at least one, and only
    /// a destroyed part is zero.
    /// </summary>
    private static int PercentOf(ModuleState module)
    {
        if (module.IntegrityMax <= 0 || module.Integrity >= module.IntegrityMax)
        {
            return FullCondition;
        }

        if (module.Integrity <= 0)
        {
            return 0;
        }

        return Math.Clamp((int)Math.Floor(module.Integrity / module.IntegrityMax * FullCondition), 1, FullCondition - 1);
    }

    private async Task WriteReportsAsync(
        CombatBattleEntity battle,
        IReadOnlyList<CombatSideEntity> sides,
        IReadOnlyList<CombatFleetEntity> fleets,
        IReadOnlyList<CombatSquadronEntity> squadrons,
        IReadOnlyDictionary<long, string> fleetNames,
        ShipCatalogDto catalog,
        BattleState finalState,
        BattleConsequences consequences,
        CancellationToken cancellationToken)
    {
        Dictionary<long, HashSet<long>> seenBySide = [];
        Dictionary<int, string> classOfHullPart = catalog.Hulls.ToDictionary(hull => hull.Id, hull => hull.PartGroupNameKey);
        Dictionary<int, string> classOfHullGroup = catalog.Hulls
            .GroupBy(hull => hull.PartGroupId)
            .ToDictionary(group => group.Key, group => group.First().PartGroupNameKey);
        Dictionary<string, string> nicknames = (await _players
            .GetNicknamesAsync([.. fleets.Select(entry => entry.PlayerId).Distinct()], cancellationToken)
            .ConfigureAwait(false))
            .ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.Ordinal);
        Aetheris.Combat.Engine.CombatSettings engine = _setup.Settings().ToEngine();

        foreach (BattlePlayerConsequences player in consequences.Players)
        {
            CombatFleetEntity? own = fleets.FirstOrDefault(entry => entry.PlayerId == player.PlayerId);

            if (own is null)
            {
                continue;
            }

            CombatSideEntity side = sides.Single(entry => entry.Id == own.SideId);

            if (!seenBySide.TryGetValue(side.Id, out HashSet<long>? seen))
            {
                seen = await EverSeenAsync(battle, checked((int)side.Id), finalState, engine, cancellationToken).ConfigureAwait(false);
                seenBySide[side.Id] = seen;
            }

            // Only the ships the side saw are counted, and only by the type of the hull.
            var enemyLosses = finalState.Ships
                .Where(ship => ship.SideId != side.Id && seen.Contains(ship.ShipId))
                .GroupBy(ship => ship.HullGroupId)
                .OrderBy(group => group.Key)
                .Select(group => new
                {
                    hull_group_id = group.Key,
                    class_name_key = classOfHullGroup.GetValueOrDefault(group.Key),
                    count = group.Count(ship => ship.Destroyed),
                    seen = group.Count(),
                })
                .ToList();
            string[] opponents =
            [
                .. fleets
                    .Where(entry => entry.SideId != own.SideId)
                    .Select(entry => nicknames.GetValueOrDefault(entry.PlayerId))
                    .OfType<string>()
                    .Distinct(StringComparer.Ordinal)
                    .Order(StringComparer.Ordinal),
            ];
            var ownFleets = fleets
                .Where(entry => entry.PlayerId == player.PlayerId)
                .OrderBy(entry => entry.FleetId)
                .Select(entry =>
                {
                    long[] members = [.. squadrons.Where(squadron => squadron.FleetId == entry.FleetId).SelectMany(squadron => squadron.ShipIds).Distinct()];

                    return new
                    {
                        fleet_id = entry.FleetId,
                        name = fleetNames.GetValueOrDefault(entry.FleetId, string.Empty),
                        ships_before = members.Length,
                        ships_after = finalState.Ships.Count(ship => !ship.Destroyed && members.Contains(ship.ShipId)),
                    };
                })
                .ToList();
            string result = side.Winner switch
            {
                true => ResultVictory,
                false => ResultDefeat,
                null => ResultDraw,
            };
            string payload = JsonSerializer.Serialize(new
            {
                battle_id = battle.Id,
                result,
                role = side.Role,
                cycles = battle.Cycle + 1,
                max_cycles = _setup.Settings().MaxCycles,
                sector_id = battle.SectorId,
                opponents,
                fleets = ownFleets,
                losses = player.Losses.Select(line => new
                {
                    design_id = line.DesignId,
                    design_name = line.DesignName,
                    class_name_key = classOfHullPart.GetValueOrDefault(line.HullPartTypeId),
                    count = line.Count,
                    crew = line.Crew,
                }),
                damaged = player.Damaged.Select(ship => new
                {
                    ship_id = ship.ShipId,
                    design_id = ship.DesignId,
                    design_name = ship.DesignName,
                    class_name_key = classOfHullPart.GetValueOrDefault(ship.HullPartTypeId),
                    hull_percent = ship.HullPercent,
                    modules_destroyed = ship.ModulesDestroyed,
                }),
                debris = player.Debris.Select(line => new { resource_type_id = line.ResourceTypeId, amount = line.Amount }),
                enemy_losses = enemyLosses,
                fleets_lost = player.FleetsLost,
            });

            await _mail.SendSystemAsync(player.PlayerId, MailCategoryCodes.Report, ReportTextKey, payload, ReportKind, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Finds every ship of the other sides that a side saw at the start of some cycle or at the end.
    /// </summary>
    private async Task<HashSet<long>> EverSeenAsync(
        CombatBattleEntity battle,
        int sideId,
        BattleState finalState,
        Aetheris.Combat.Engine.CombatSettings engine,
        CancellationToken cancellationToken)
    {
        HashSet<long> seen = [.. Visibility.EnemiesSeenBy(finalState, sideId, engine)];

        for (int cycle = 0; cycle <= battle.Cycle; cycle++)
        {
            BattleState? state = await _states.ReadAsync(battle.Id, cycle, cancellationToken).ConfigureAwait(false);

            if (state is not null)
            {
                seen.UnionWith(Visibility.EnemiesSeenBy(state, sideId, engine));
            }
        }

        return seen;
    }
}
