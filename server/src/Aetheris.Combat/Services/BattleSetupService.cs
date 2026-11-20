using System.Globalization;
using System.Text.Json;
using Aetheris.Combat.Configuration;
using Aetheris.Combat.Data;
using Aetheris.Combat.Data.Entities;
using Aetheris.Combat.Engine;
using Aetheris.Core.Configuration;
using Aetheris.Fleet;
using Aetheris.Fleet.Api;
using Aetheris.Production;
using Aetheris.Production.Api;
using Microsoft.EntityFrameworkCore;
using CombatSettings = Aetheris.Combat.Configuration.CombatSettings;

namespace Aetheris.Combat.Services;

/// <summary>
/// The deployment zone of a side as the battle keeps it (task 00064): a rectangle on the field and the edge it lies at.
/// </summary>
/// <param name="Edge">The edge: <c>west</c>, <c>east</c>, <c>south</c> or <c>north</c>.</param>
/// <param name="MinX">The left edge of the rectangle.</param>
/// <param name="MinY">The lower edge of the rectangle.</param>
/// <param name="MaxX">The right edge of the rectangle.</param>
/// <param name="MaxY">The upper edge of the rectangle.</param>
public sealed record DeploymentZone(string Edge, double MinX, double MinY, double MaxX, double MaxY)
{
    /// <summary>
    /// Reads a zone from its document.
    /// </summary>
    /// <param name="json">The document the battle kept.</param>
    /// <returns>The zone.</returns>
    public static DeploymentZone Parse(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement root = document.RootElement;

        return new DeploymentZone(
            root.GetProperty("edge").GetString() ?? BattleFactory.WestEdge,
            root.GetProperty("minX").GetDouble(),
            root.GetProperty("minY").GetDouble(),
            root.GetProperty("maxX").GetDouble(),
            root.GetProperty("maxY").GetDouble());
    }

    /// <summary>
    /// Builds the zone at the edge a fleet that joins a battle flies in from.
    /// </summary>
    /// <param name="bearing">The angle of the direction the fleet flies in, in radians.</param>
    /// <param name="settings">The settings of the battles.</param>
    /// <returns>The zone.</returns>
    public static DeploymentZone FromBearing(double bearing, CombatSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        return Parse(BattleFactory.Zone(BattleFactory.EdgeOf(bearing), bearing, settings));
    }

    /// <summary>
    /// Gives the point of a place in the zone. The place is two shares: along the edge, and in depth from
    /// the own edge, where zero is the edge itself.
    /// </summary>
    /// <param name="along">The share along the edge, from zero to one.</param>
    /// <param name="depth">The share in depth, from zero to one.</param>
    /// <returns>The point.</returns>
    public Vec3 Point(double along, double depth)
    {
        double width = MaxX - MinX;
        double height = MaxY - MinY;

        return Edge switch
        {
            BattleFactory.WestEdge => new Vec3(MinX + (depth * width), MinY + (along * height), 0),
            BattleFactory.EastEdge => new Vec3(MaxX - (depth * width), MinY + (along * height), 0),
            BattleFactory.SouthEdge => new Vec3(MinX + (along * width), MinY + (depth * height), 0),
            _ => new Vec3(MinX + (along * width), MaxY - (depth * height), 0),
        };
    }

    /// <summary>Tells whether a point lies inside the zone.</summary>
    /// <param name="point">The point.</param>
    /// <returns><see langword="true"/> when it does.</returns>
    public bool Contains(Vec3 point) => point.X >= MinX && point.X <= MaxX && point.Y >= MinY && point.Y <= MaxY;

    /// <summary>Tells whether the edge runs along the second axis of the field, so the ships line up along it.</summary>
    public bool EdgeAlongSecondAxis => Edge is BattleFactory.WestEdge or BattleFactory.EastEdge;
}

/// <summary>
/// What the split of the hold of a fleet wrote (task 00066).
/// </summary>
/// <param name="Holds">The holds of the ships that carry rounds or drones, staged.</param>
/// <param name="Free">The room left in the hold of every ship before the battle, in tonnes.</param>
public sealed record SplitHoldResult(IReadOnlyList<CombatShipHoldEntity> Holds, IReadOnlyDictionary<long, double> Free);

/// <summary>
/// A formation as it was applied to a battle (task 00065): the squadron rows that were written and the squadrons of the
/// formation, which hold the wanted shares of the common hold.
/// </summary>
/// <param name="Squadrons">The new squadron rows, saved.</param>
/// <param name="Plan">The squadrons of the formation.</param>
public sealed record AppliedFormation(IReadOnlyList<CombatSquadronEntity> Squadrons, IReadOnlyList<BattleSquadronDto> Plan);

/// <summary>
/// Builds the state of a battle from the formations of its fleets and keeps it in step with the squadrons
/// that the players edit (task 00065).
/// </summary>
/// <remarks>
/// The rows of the squadrons are the truth about who stands in which squadron and where it is deployed;
/// the state of the engine is the truth about what the ships are and where they are after a segment.
/// <see cref="Compose"/> puts the two together.
/// </remarks>
public sealed class BattleSetupService
{
    /// <summary>The middle of a line of ships: the share of its length the center is at.</summary>
    private const double Half = 0.5d;

    private readonly CombatDbContext _dbContext;
    private readonly ICombatFleets _fleets;
    private readonly IProductionModule _production;
    private readonly ShipStateBuilder _ships;
    private readonly IGameConfig _config;

    /// <summary>
    /// Initializes a new instance of the <see cref="BattleSetupService"/> class.
    /// </summary>
    /// <param name="dbContext">The combat context.</param>
    /// <param name="fleets">The fleet contract: formations, holds.</param>
    /// <param name="production">The production catalog.</param>
    /// <param name="ships">The mapper from the ships to the states of the engine.</param>
    /// <param name="config">The game configuration.</param>
    public BattleSetupService(
        CombatDbContext dbContext,
        ICombatFleets fleets,
        IProductionModule production,
        ShipStateBuilder ships,
        IGameConfig config)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(fleets);
        ArgumentNullException.ThrowIfNull(production);
        ArgumentNullException.ThrowIfNull(ships);
        ArgumentNullException.ThrowIfNull(config);

        _dbContext = dbContext;
        _fleets = fleets;
        _production = production;
        _ships = ships;
        _config = config;
    }

    /// <summary>
    /// Builds the squadrons of a fleet from one of its formations and writes them. The fleet's earlier
    /// squadrons and the holds of its ships in this battle are replaced.
    /// </summary>
    /// <param name="battle">The battle.</param>
    /// <param name="combatFleet">The fleet in the battle.</param>
    /// <param name="formationId">The formation to apply, or <see langword="null"/> for the default one.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The new squadrons, saved, with the squadrons of the formation.</returns>
    public async Task<AppliedFormation> ApplyFormationAsync(
        CombatBattleEntity battle,
        CombatFleetEntity combatFleet,
        long? formationId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(battle);
        ArgumentNullException.ThrowIfNull(combatFleet);

        IReadOnlyList<BattleFormationDto> formations = await _fleets.GetBattleFormationsAsync(combatFleet.FleetId, cancellationToken).ConfigureAwait(false);
        BattleFormationDto formation = (formationId is null
                ? formations.FirstOrDefault(entry => entry.IsDefault)
                : formations.FirstOrDefault(entry => entry.Id == formationId.Value))
            ?? throw new InvalidOperationException("The fleet has no battle formation.");

        List<CombatSquadronEntity> old = await _dbContext.Squadrons
            .Where(entry => entry.BattleId == battle.Id && entry.FleetId == combatFleet.FleetId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        _dbContext.Squadrons.RemoveRange(old);

        List<CombatSquadronEntity> created = [];

        foreach (BattleSquadronDto squadron in formation.Squadrons)
        {
            created.Add(new CombatSquadronEntity
            {
                BattleId = battle.Id,
                SideId = combatFleet.SideId,
                FleetId = combatFleet.FleetId,
                Name = squadron.Name,
                BehaviorCode = squadron.BehaviorCode,
                TargetRuleCode = squadron.TargetRuleCode,
                DeployX = squadron.DeployX,
                DeployY = squadron.DeployY,
                FormationSquadronId = squadron.Id,
                ShipIds = [.. squadron.ShipIds],
            });
        }

        _dbContext.Squadrons.AddRange(created);
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new AppliedFormation(created, formation.Squadrons);
    }

    /// <summary>
    /// Splits the shared hold of a fleet over its ships: the rounds go by the magazines of the weapons, and the
    /// drones go to the carriers by the room of their holds. The result is written as the holds of the ships in
    /// this battle.
    /// </summary>
    /// <param name="battle">The battle.</param>
    /// <param name="fleetId">The fleet.</param>
    /// <param name="ships">The states of the ships of the fleet.</param>
    /// <param name="plan">The squadrons of the applied formation: their wanted shares of the hold replace the automatic split for the parts they name.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The holds of the ships that carry rounds or drones, staged, and the room left in every hold.</returns>
    public async Task<SplitHoldResult> SplitHoldAsync(
        CombatBattleEntity battle,
        long fleetId,
        IReadOnlyList<ShipState> ships,
        IReadOnlyList<BattleSquadronDto> plan,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(battle);
        ArgumentNullException.ThrowIfNull(ships);
        ArgumentNullException.ThrowIfNull(plan);

        BattleHoldDto hold = await _fleets.GetBattleHoldAsync(fleetId, cancellationToken).ConfigureAwait(false);
        ShipCatalogDto catalog = await _production.GetShipCatalogAsync(cancellationToken).ConfigureAwait(false);
        (List<HoldStack> stacks, List<HoldStack> droneStacks) = StocksOf(hold, catalog);
        Dictionary<long, long> capacity = hold.Ships.ToDictionary(entry => entry.ShipId, entry => entry.Capacity);
        List<ShipHoldSpec> specs = SpecsOf(ships, capacity);

        // The drones are only carried by the ships that can launch them: the carriers.
        HashSet<long> carrierIds = [.. ships.Where(ship => ship.IsCarrier).Select(ship => ship.ShipId)];
        List<ShipHoldSpec> carriers = [.. specs.Where(spec => carrierIds.Contains(spec.ShipId))];
        HoldPreference? preference = Preference(plan, [.. stacks, .. droneStacks], specs, carrierIds);

        HoldSplit split = HoldSplitter.Split(new FleetHold(stacks), specs, preference);
        HoldSplit droneSplit = carriers.Count == 0 || droneStacks.Count == 0
            ? new HoldSplit([])
            : HoldSplitter.Split(new FleetHold(droneStacks), carriers, preference);
        long[] shipIds = [.. ships.Select(ship => ship.ShipId)];
        List<CombatShipHoldEntity> old = await _dbContext.ShipHolds
            .Where(entry => entry.BattleId == battle.Id && shipIds.Contains(entry.ShipId))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        _dbContext.ShipHolds.RemoveRange(old);
        List<CombatShipHoldEntity> written = [];

        foreach (ShipHoldShare share in split.Shares.Concat(droneSplit.Shares))
        {
            foreach (HoldAssignment assignment in share.Assignments.Where(entry => entry.Count > 0))
            {
                written.Add(new CombatShipHoldEntity
                {
                    BattleId = battle.Id,
                    ShipId = assignment.ShipId,
                    Kind = assignment.Kind,
                    PartTypeId = assignment.PartTypeId,
                    Quantity = assignment.Count,
                });
            }
        }

        _dbContext.ShipHolds.AddRange(written);
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new SplitHoldResult(written, hold.Ships.ToDictionary(entry => entry.ShipId, entry => (double)entry.Free));
    }

    /// <summary>
    /// Takes the stock of a fleet that a battle splits over its ships: the rounds of the weapons and the drones.
    /// </summary>
    /// <param name="hold">The hold of the fleet.</param>
    /// <param name="catalog">The production catalog.</param>
    /// <returns>The stacks of the rounds and the stacks of the drones.</returns>
    public static (List<HoldStack> Rounds, List<HoldStack> Drones) StocksOf(BattleHoldDto hold, ShipCatalogDto catalog)
    {
        ArgumentNullException.ThrowIfNull(hold);
        ArgumentNullException.ThrowIfNull(catalog);

        // The rounds are not modules of a ship: the catalog keeps them in a list of their own.
        HashSet<int> rounds = [.. catalog.Ammunition.Select(round => round.Id)];
        Dictionary<int, ShipHullDto> droneHulls = catalog.Hulls.Where(hull => hull.Drone is not null).ToDictionary(hull => hull.Id);

        return (
            [
                .. hold.Parts
                    .Where(part => rounds.Contains(part.PartTypeId))
                    .Select(part => new HoldStack(part.PartTypeId, (int)Math.Min(int.MaxValue, part.Quantity), 0d, HoldKinds.Ammo)),
            ],
            [
                .. hold.Parts
                    .Where(part => droneHulls.ContainsKey(part.PartTypeId))
                    .Select(part => new HoldStack(part.PartTypeId, (int)Math.Min(int.MaxValue, part.Quantity), (double)droneHulls[part.PartTypeId].Weight, HoldKinds.Drone)),
            ]);
    }

    /// <summary>
    /// Builds what every ship asks of the common stock: the room of its hold and the magazines of its weapons.
    /// </summary>
    /// <param name="ships">The ships.</param>
    /// <param name="capacity">The room of the hold of every ship, in tonnes.</param>
    /// <returns>The specifications of the holds.</returns>
    public static List<ShipHoldSpec> SpecsOf(IReadOnlyList<ShipState> ships, IReadOnlyDictionary<long, long> capacity)
    {
        ArgumentNullException.ThrowIfNull(ships);
        ArgumentNullException.ThrowIfNull(capacity);

        return
        [
            .. ships.Select(ship => new ShipHoldSpec(
                ship.ShipId,
                capacity.GetValueOrDefault(ship.ShipId),
                [
                    .. ship.Modules
                        .Where(module => module.Facts.AmmoPartTypeId > 0 && module.Facts.Magazine > 0)
                        .GroupBy(module => module.Facts.AmmoPartTypeId)
                        .Select(group => new HoldNeed(group.Key, (int)group.Sum(module => module.Facts.Magazine), HoldKinds.Ammo)),
                ])),
        ];
    }

    /// <summary>
    /// Turns the wanted shares of the squadrons of a formation into counts per ship. A squadron that wants a share of a
    /// stock gets that part of the stock, split over its own ships by the usual rule (the rounds by the magazines, the
    /// drones by the room of the carriers). A stock no squadron names stays with the automatic split.
    /// </summary>
    /// <param name="plan">The squadrons of the formation.</param>
    /// <param name="stacks">The common stock of the fleet.</param>
    /// <param name="specs">The holds of the ships and what they want.</param>
    /// <param name="carrierIds">The ships that can launch drones.</param>
    /// <returns>The counts, or <see langword="null"/> when no squadron names a share.</returns>
    public static HoldPreference? Preference(
        IReadOnlyList<BattleSquadronDto> plan,
        IReadOnlyList<HoldStack> stacks,
        IReadOnlyList<ShipHoldSpec> specs,
        IReadOnlySet<long> carrierIds)
    {
        List<HoldAssignment> assignments = [];

        foreach (BattleSquadronDto squadron in plan)
        {
            foreach (BattleHoldShareDto share in squadron.HoldShares.Where(entry => entry.Share > 0f))
            {
                HoldStack? stack = stacks.FirstOrDefault(entry => entry.PartTypeId == share.PartTypeId && entry.Kind == share.Kind);

                if (stack is null)
                {
                    continue;
                }

                HashSet<long> members = [.. squadron.ShipIds];
                List<ShipHoldSpec> receivers =
                [
                    .. specs.Where(spec => members.Contains(spec.ShipId)
                        && (share.Kind != HoldKinds.Drone || carrierIds.Contains(spec.ShipId))),
                ];
                int count = (int)Math.Floor(stack.Count * (double)share.Share);

                if (count <= 0 || receivers.Count == 0)
                {
                    continue;
                }

                HoldSplit part = HoldSplitter.Split(new FleetHold([stack with { Count = count }]), receivers, null);
                assignments.AddRange(part.Shares.SelectMany(entry => entry.Assignments));
            }
        }

        return assignments.Count == 0 ? null : new HoldPreference(assignments);
    }

    /// <summary>
    /// Gives the ships the rounds and the drones of the holds the split wrote.
    /// </summary>
    /// <param name="ships">The ships.</param>
    /// <param name="holds">The holds of the ships.</param>
    /// <returns>The ships with their rounds.</returns>
    public static IReadOnlyList<ShipState> WithHolds(IReadOnlyList<ShipState> ships, IEnumerable<CombatShipHoldEntity> holds)
    {
        ArgumentNullException.ThrowIfNull(ships);
        ArgumentNullException.ThrowIfNull(holds);

        ILookup<long, CombatShipHoldEntity> heldBy = holds.ToLookup(entry => entry.ShipId);

        return
        [
            .. ships.Select(ship => ship with
            {
                Ammo = heldBy[ship.ShipId]
                    .Where(entry => entry.Kind == HoldKinds.Ammo)
                    .ToDictionary(entry => entry.PartTypeId, entry => (int)Math.Min(int.MaxValue, entry.Quantity)),
                HoldDrones = heldBy[ship.ShipId]
                    .Where(entry => entry.Kind == HoldKinds.Drone)
                    .ToDictionary(entry => entry.PartTypeId, entry => (int)Math.Min(int.MaxValue, entry.Quantity)),
            }),
        ];
    }

    /// <summary>
    /// Reads the mass of one drone of every drone hull of the catalog, by the part of the drone.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The mass of one drone, by part.</returns>
    public async Task<IReadOnlyDictionary<int, decimal>> ReadDroneWeightsAsync(CancellationToken cancellationToken)
    {
        ShipCatalogDto catalog = await _production.GetShipCatalogAsync(cancellationToken).ConfigureAwait(false);

        return catalog.Hulls.Where(hull => hull.Drone is not null).ToDictionary(hull => hull.Id, hull => hull.Weight);
    }

    /// <summary>
    /// Builds the states of ships that are new to the battle: from the fleet rows, with the side and the
    /// squadron they stand in. The rounds are given by <see cref="WithHolds"/> and the places by <see cref="Place"/>.
    /// </summary>
    /// <param name="squadrons">The squadrons of the ships.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The states, in the order of the ship identifiers.</returns>
    public async Task<IReadOnlyList<ShipState>> BuildShipsAsync(
        IReadOnlyCollection<CombatSquadronEntity> squadrons,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(squadrons);

        long[] shipIds = [.. squadrons.SelectMany(entry => entry.ShipIds).Distinct()];
        IReadOnlyList<ShipState> states = await _ships.BuildAsync(shipIds, cancellationToken).ConfigureAwait(false);
        Dictionary<long, CombatSquadronEntity> owner = [];

        foreach (CombatSquadronEntity squadron in squadrons)
        {
            foreach (long shipId in squadron.ShipIds)
            {
                owner[shipId] = squadron;
            }
        }

        return
        [
            .. states.Select(state =>
            {
                CombatSquadronEntity squadron = owner[state.ShipId];

                return state with
                {
                    SideId = checked((int)squadron.SideId),
                    SquadronId = checked((int)squadron.Id),
                };
            }),
        ];
    }

    /// <summary>
    /// Puts the ships on the places of their squadrons in the zone of their side. A squadron is a line of
    /// ships, centered on the place of the squadron and spread along the edge by the spacing of the settings.
    /// </summary>
    /// <param name="ships">The ships.</param>
    /// <param name="squadrons">The squadrons.</param>
    /// <param name="zones">The zone of every side, by the identifier of the side.</param>
    /// <param name="entryZones">The zone of a fleet that joined with a direction, by the identifier of the fleet. It replaces the zone of the side.</param>
    /// <param name="settings">The settings of the battles.</param>
    /// <returns>The ships on their places.</returns>
    public static IReadOnlyList<ShipState> Place(
        IReadOnlyList<ShipState> ships,
        IReadOnlyCollection<CombatSquadronEntity> squadrons,
        IReadOnlyDictionary<long, DeploymentZone> zones,
        IReadOnlyDictionary<long, DeploymentZone> entryZones,
        CombatSettings settings)
    {
        ArgumentNullException.ThrowIfNull(ships);
        ArgumentNullException.ThrowIfNull(squadrons);
        ArgumentNullException.ThrowIfNull(zones);
        ArgumentNullException.ThrowIfNull(entryZones);
        ArgumentNullException.ThrowIfNull(settings);

        Dictionary<long, Vec3> where = [];

        foreach (CombatSquadronEntity squadron in squadrons)
        {
            DeploymentZone zone = entryZones.TryGetValue(squadron.FleetId, out DeploymentZone? entry) ? entry : zones[squadron.SideId];
            Vec3 center = zone.Point(squadron.DeployX, squadron.DeployY);
            long[] members = [.. squadron.ShipIds.Order()];

            for (int i = 0; i < members.Length; i++)
            {
                double shift = (i - ((members.Length - 1) * Half)) * settings.ShipSpacing;
                where[members[i]] = zone.EdgeAlongSecondAxis
                    ? new Vec3(center.X, center.Y + shift, 0)
                    : new Vec3(center.X + shift, center.Y, 0);
            }
        }

        return [.. ships.Select(ship => where.TryGetValue(ship.ShipId, out Vec3 point) ? ship with { Position = point } : ship)];
    }

    /// <summary>
    /// Puts the squadrons of the rows into the state: who stands in which squadron, with the behavior and
    /// the rule of the targets of the row, and every ship with the side and the squadron it stands in.
    /// An order that a squadron already holds in the state is kept for the same squadron.
    /// </summary>
    /// <param name="state">The state to start from.</param>
    /// <param name="squadrons">The squadron rows.</param>
    /// <param name="logic">The logic codes of the behaviors and of the rules, by neutral code.</param>
    /// <returns>The state with the squadrons of the rows.</returns>
    public static BattleState Compose(BattleState state, IReadOnlyCollection<CombatSquadronEntity> squadrons, BattleLogic logic)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(squadrons);
        ArgumentNullException.ThrowIfNull(logic);

        Dictionary<int, SquadronOrder> kept = state.Squadrons.ToDictionary(entry => entry.SquadronId, entry => entry.Order);
        Dictionary<long, CombatSquadronEntity> owner = [];

        foreach (CombatSquadronEntity squadron in squadrons)
        {
            foreach (long shipId in squadron.ShipIds)
            {
                owner[shipId] = squadron;
            }
        }

        List<SquadronState> composed =
        [
            .. squadrons.OrderBy(entry => entry.Id).Select(squadron =>
            {
                int id = checked((int)squadron.Id);
                SquadronOrder order = kept.TryGetValue(id, out SquadronOrder? existing)
                    ? existing with { BehaviorLogic = logic.Behavior(squadron.BehaviorCode), TargetRuleLogic = logic.TargetRule(squadron.TargetRuleCode) }
                    : new SquadronOrder([], logic.Behavior(squadron.BehaviorCode), logic.TargetRule(squadron.TargetRuleCode), null, null, default, false, null);

                return new SquadronState(id, checked((int)squadron.SideId), squadron.Name, [.. squadron.ShipIds.Order()], order);
            }),
        ];

        List<ShipState> ships =
        [
            .. state.Ships.Select(ship => owner.TryGetValue(ship.ShipId, out CombatSquadronEntity? squadron)
                ? ship with { SideId = checked((int)squadron.SideId), SquadronId = checked((int)squadron.Id) }
                : ship),
        ];

        return state with { Squadrons = composed, Ships = ships };
    }

    /// <summary>
    /// Reads the logic codes of the behaviors and of the rules of the targets.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The logic codes by neutral code.</returns>
    public async Task<BattleLogic> ReadLogicAsync(CancellationToken cancellationToken)
    {
        Dictionary<string, string> behaviors = await _dbContext.Behaviors.AsNoTracking()
            .ToDictionaryAsync(entry => entry.Code, entry => entry.LogicCode, cancellationToken)
            .ConfigureAwait(false);
        Dictionary<string, string> rules = await _dbContext.TargetRules.AsNoTracking()
            .ToDictionaryAsync(entry => entry.Code, entry => entry.LogicCode, cancellationToken)
            .ConfigureAwait(false);

        return new BattleLogic(behaviors, rules);
    }

    /// <summary>
    /// The settings of the battles in this request.
    /// </summary>
    /// <returns>The settings.</returns>
    public CombatSettings Settings() => CombatSettings.FromConfig(_config);

    /// <summary>
    /// The field of a battle: the size from the settings and the bodies copied onto it.
    /// </summary>
    /// <param name="battleId">The battle.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The field.</returns>
    public async Task<FieldState> ReadFieldAsync(long battleId, CancellationToken cancellationToken)
    {
        CombatSettings settings = Settings();
        List<FieldObject> objects = await _dbContext.FieldObjects.AsNoTracking()
            .Where(entry => entry.BattleId == battleId)
            .OrderBy(entry => entry.Id)
            .Select(entry => new FieldObject(entry.Kind, new Vec3(entry.X, entry.Y, 0), entry.Radius))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new FieldState(settings.FieldWidth, settings.FieldHeight, objects);
    }

    /// <summary>
    /// Builds the zones of the sides of a battle.
    /// </summary>
    /// <param name="battleId">The battle.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The zone of every side, by the identifier of the side.</returns>
    public async Task<Dictionary<long, DeploymentZone>> ReadZonesAsync(long battleId, CancellationToken cancellationToken)
    {
        List<CombatSideEntity> sides = await _dbContext.Sides.AsNoTracking()
            .Where(entry => entry.BattleId == battleId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return sides.ToDictionary(entry => entry.Id, entry => DeploymentZone.Parse(entry.ZoneJson));
    }

    /// <summary>
    /// Builds the zones of the fleets that joined a battle with a direction: each at the edge the fleet came from.
    /// </summary>
    /// <param name="battleId">The battle.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The zone of every such fleet, by the identifier of the fleet.</returns>
    public async Task<Dictionary<long, DeploymentZone>> ReadEntryZonesAsync(long battleId, CancellationToken cancellationToken)
    {
        CombatSettings settings = Settings();
        List<(long FleetId, double Bearing)> rows = (await _dbContext.CombatFleets.AsNoTracking()
                .Where(entry => entry.BattleId == battleId && entry.ApproachBearing != null)
                .Select(entry => new { entry.FleetId, Bearing = entry.ApproachBearing!.Value })
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false))
            .Select(entry => (entry.FleetId, entry.Bearing))
            .ToList();

        return rows.ToDictionary(entry => entry.FleetId, entry => DeploymentZone.FromBearing(entry.Bearing, settings));
    }

    /// <summary>
    /// Tells the key a number is written with in a document, so the keys of the squadrons are text-safe.
    /// </summary>
    /// <param name="id">The identifier.</param>
    /// <returns>The text.</returns>
    public static string Key(long id) => id.ToString(CultureInfo.InvariantCulture);
}

/// <summary>
/// The logic codes of the behaviors and of the rules of the targets: the engine knows the logic codes, the
/// players choose the neutral codes of the references.
/// </summary>
/// <param name="Behaviors">The logic code of every behavior, by neutral code.</param>
/// <param name="TargetRules">The logic code of every rule of the targets, by neutral code.</param>
public sealed record BattleLogic(IReadOnlyDictionary<string, string> Behaviors, IReadOnlyDictionary<string, string> TargetRules)
{
    /// <summary>The logic code of a behavior.</summary>
    /// <param name="code">The neutral code.</param>
    /// <returns>The logic code; a code that no longer exists stands.</returns>
    public string Behavior(string code) => Behaviors.TryGetValue(code, out string? logic) ? logic : BehaviorLogics.Stand;

    /// <summary>The logic code of a rule of the targets.</summary>
    /// <param name="code">The neutral code.</param>
    /// <returns>The logic code; a code that no longer exists falls back to the nearest.</returns>
    public string TargetRule(string code) => TargetRules.TryGetValue(code, out string? logic) ? logic : TargetRuleLogics.Nearest;
}

/// <summary>
/// Some of a kind of stock a ship is given by hand in the deployment (task 00065).
/// </summary>
/// <param name="Kind">The kind of the stock: <c>ammo</c> or <c>drone</c>.</param>
/// <param name="PartTypeId">The part: a round or a drone.</param>
/// <param name="Quantity">How many.</param>
public sealed record CombatHoldItem(string Kind, int PartTypeId, long Quantity);
