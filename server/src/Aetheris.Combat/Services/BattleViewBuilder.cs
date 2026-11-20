using System.Text.Json;
using Aetheris.Combat.Api;
using Aetheris.Combat.Data.Entities;
using Aetheris.Combat.Engine;
using Aetheris.Fleet.Api;
using CombatSettings = Aetheris.Combat.Configuration.CombatSettings;

namespace Aetheris.Combat.Services;

/// <summary>
/// Builds what one side may know of a battle (task 00065): its own ships and squadrons in full, and of
/// the enemy only the ships it sees now. A ship, a squadron, a line of the log or a point of a track of the
/// enemy that the side does not see is not in the answer: the check is here, not in the client.
/// </summary>
public static class BattleViewBuilder
{
    /// <summary>
    /// Finds the enemy ships a side sees. The rules are the ones of the engine (<see cref="Visibility"/>).
    /// </summary>
    /// <param name="state">The state.</param>
    /// <param name="sideId">The side that looks.</param>
    /// <param name="engine">The settings of the engine.</param>
    /// <returns>The identifiers of the enemy ships the side sees.</returns>
    public static HashSet<long> EnemiesSeenBy(BattleState state, int sideId, Aetheris.Combat.Engine.CombatSettings engine) =>
        Visibility.EnemiesSeenBy(state, sideId, engine);

    /// <summary>
    /// Builds the view of a battle for one side.
    /// </summary>
    /// <param name="battle">The battle.</param>
    /// <param name="role">The role of the side.</param>
    /// <param name="sideId">The side.</param>
    /// <param name="zone">The zone of the side.</param>
    /// <param name="state">The state at the start of the cycle.</param>
    /// <param name="squadrons">The squadron rows of the side.</param>
    /// <param name="orders">The orders of the side for this cycle.</param>
    /// <param name="formations">The formations of the fleets of the player, by fleet.</param>
    /// <param name="ready">Whether the player's fleets are ready.</param>
    /// <param name="settings">The settings of the battles.</param>
    /// <returns>The view.</returns>
    public static BattleViewDto Build(
        CombatBattleEntity battle,
        string role,
        int sideId,
        DeploymentZone zone,
        BattleState state,
        IReadOnlyCollection<CombatSquadronEntity> squadrons,
        IReadOnlyCollection<CombatOrderEntity> orders,
        IReadOnlyDictionary<long, IReadOnlyList<BattleFormationDto>> formations,
        bool ready,
        CombatSettings settings)
    {
        ArgumentNullException.ThrowIfNull(battle);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(squadrons);
        ArgumentNullException.ThrowIfNull(orders);
        ArgumentNullException.ThrowIfNull(formations);
        ArgumentNullException.ThrowIfNull(settings);

        Dictionary<long, ShipState> ships = state.Ships.ToDictionary(ship => ship.ShipId);
        Dictionary<long, CombatOrderDocument> given = [];

        foreach (CombatOrderEntity order in orders)
        {
            CombatOrderDocument? document = JsonSerializer.Deserialize<CombatOrderDocument>(order.OrderJson);

            if (document is not null)
            {
                given[order.SquadronId] = document;
            }
        }

        List<BattleSquadronViewDto> mine =
        [
            .. squadrons.OrderBy(squadron => squadron.Id).Select(squadron => new BattleSquadronViewDto(
                squadron.Id,
                squadron.Name,
                squadron.FleetId,
                [.. squadron.ShipIds.Order()],
                squadron.BehaviorCode,
                squadron.TargetRuleCode,
                given.GetValueOrDefault(squadron.Id),
                squadron.DeployX,
                squadron.DeployY,
                [.. squadron.ShipIds.Order().Where(ships.ContainsKey).Select(id => ShipView(ships[id]))])),
        ];

        HashSet<long> seen = EnemiesSeenBy(state, sideId, settings.ToEngine());
        List<VisibleEnemyDto> enemies =
        [
            .. state.Ships
                .Where(ship => seen.Contains(ship.ShipId))
                .OrderBy(ship => ship.ShipId)
                .Select(ship => new VisibleEnemyDto(ship.ShipId, ship.Position.X, ship.Position.Y, ship.HullGroupId, state.Cycle)),
        ];

        return new BattleViewDto(
            battle.Id,
            battle.Phase,
            battle.Cycle,
            settings.MaxCycles,
            battle.PhaseEndsAt,
            new BattleFieldDto(
                state.Field.Width,
                state.Field.Height,
                [.. state.Field.Objects.Select(body => new BattleFieldObjectDto(body.Kind, body.Center.X, body.Center.Y, body.Radius))]),
            new BattleZoneDto(zone.Edge, zone.MinX, zone.MinY, zone.MaxX, zone.MaxY),
            mine,
            enemies,
            [
                .. formations.OrderBy(entry => entry.Key).Select(entry => new BattleFleetFormationsDto(
                    entry.Key,
                    [.. entry.Value.Select(formation => new BattleFormationItemDto(formation.Id, formation.Name, formation.IsDefault))])),
            ],
            ready,
            role,
            battle.IsTraining);
    }

    /// <summary>
    /// Builds what a segment did for one side.
    /// </summary>
    /// <param name="sideId">The side.</param>
    /// <param name="before">The state at the start of the segment.</param>
    /// <param name="after">The state at the end of the segment.</param>
    /// <param name="tracks">The tracks of all the squadrons.</param>
    /// <param name="log">The log of the segment.</param>
    /// <param name="outcome">How the segment ended.</param>
    /// <param name="cycle">The cycle.</param>
    /// <param name="engine">The settings of the engine.</param>
    /// <returns>The segment as the side may read it.</returns>
    public static BattleSegmentDto BuildSegment(
        int sideId,
        BattleState before,
        BattleState after,
        IReadOnlyList<SquadronTrack> tracks,
        IReadOnlyList<BattleLogEntry> log,
        string outcome,
        int cycle,
        Aetheris.Combat.Engine.CombatSettings engine,
        LogLabels? labels = null)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        ArgumentNullException.ThrowIfNull(tracks);
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(engine);

        LogLabels names = labels ?? LogLabels.Empty;

        HashSet<int> mySquadrons = [.. before.Squadrons.Where(squadron => squadron.SideId == sideId).Select(squadron => squadron.SquadronId)];
        HashSet<long> myShips = [.. before.Ships.Where(ship => ship.SideId == sideId).Select(ship => ship.ShipId)];
        HashSet<long> seenBefore = EnemiesSeenBy(before, sideId, engine);
        HashSet<long> seenAfter = EnemiesSeenBy(after, sideId, engine);
        Dictionary<long, ShipState> startShips = before.Ships.ToDictionary(ship => ship.ShipId);
        Dictionary<long, ShipState> endShips = after.Ships.ToDictionary(ship => ship.ShipId);

        List<BattleTrackDto> mine =
        [
            .. tracks.Where(track => mySquadrons.Contains(track.SquadronId))
                .Select(track => new BattleTrackDto(track.SquadronId, [.. track.Points.Select(point => new RoutePointDto(point.X, point.Y))])),
        ];

        // Of an enemy squadron only the places where its ships were seen are given: where it stood at the
        // start and where it stood at the end, when the side saw it there, and nothing of the way between.
        List<BattleTrackDto> enemy = [];

        foreach (SquadronState squadron in before.Squadrons.Where(entry => entry.SideId != sideId))
        {
            List<RoutePointDto> points = [];

            foreach (long shipId in squadron.ShipIds)
            {
                if (seenBefore.Contains(shipId) && startShips.TryGetValue(shipId, out ShipState? start))
                {
                    points.Add(new RoutePointDto(start.Position.X, start.Position.Y));
                }

                if (seenAfter.Contains(shipId) && endShips.TryGetValue(shipId, out ShipState? end))
                {
                    points.Add(new RoutePointDto(end.Position.X, end.Position.Y));
                }
            }

            if (points.Count > 0)
            {
                enemy.Add(new BattleTrackDto(squadron.SquadronId, points));
            }
        }

        List<BattleLogLineDto> lines =
        [
            .. log
                .Where(entry => myShips.Contains(entry.ShipId)
                    || seenAfter.Contains(entry.ShipId)
                    || seenBefore.Contains(entry.ShipId)
                    || mySquadrons.Contains(entry.FromSquadronId)
                    || mySquadrons.Contains(entry.ToSquadronId))
                .Select(entry => new BattleLogLineDto(
                    entry.Tick,
                    entry.Type,
                    entry.ShipId,
                    entry.Shots,
                    entry.Hits,
                    ShipActor(entry.ShipId, sideId, startShips, endShips, before, names),
                    SquadronActor(entry.FromSquadronId, sideId, before, names),
                    SquadronActor(entry.ToSquadronId, sideId, before, names),
                    ModuleKeyOf(entry, startShips, names))),
        ];

        return new BattleSegmentDto(
            cycle,
            [.. before.Ships.Where(ship => ship.SideId == sideId).OrderBy(ship => ship.ShipId).Select(ShipView)],
            [.. after.Ships.Where(ship => ship.SideId == sideId).OrderBy(ship => ship.ShipId).Select(ShipView)],
            mine,
            enemy,
            lines,
            outcome);
    }

    private static BattleLogActorDto? ShipActor(
        long shipId,
        int sideId,
        IReadOnlyDictionary<long, ShipState> startShips,
        IReadOnlyDictionary<long, ShipState> endShips,
        BattleState before,
        LogLabels names)
    {
        if (!startShips.TryGetValue(shipId, out ShipState? ship) && !endShips.TryGetValue(shipId, out ship))
        {
            return null;
        }

        bool own = ship.SideId == sideId;
        BattleLogActorDto squadron = SquadronActor(ship.SquadronId, sideId, before, names) ?? new BattleLogActorDto(own, ship.SquadronId, 0, null, null, null);

        return squadron with
        {
            ProjectName = own ? names.ProjectNames.GetValueOrDefault(shipId) : null,
            ClassNameKey = names.ClassKeys.GetValueOrDefault(ship.HullGroupId),
        };
    }

    private static BattleLogActorDto? SquadronActor(int squadronId, int sideId, BattleState before, LogLabels names)
    {
        SquadronState? squadron = before.Squadrons.FirstOrDefault(entry => entry.SquadronId == squadronId);

        if (squadron is null)
        {
            return null;
        }

        bool own = squadron.SideId == sideId;
        int number = 1 + before.Squadrons.Count(entry => entry.SideId == squadron.SideId && entry.SquadronId < squadronId);

        return new BattleLogActorDto(own, squadronId, number, own ? names.SquadronNames.GetValueOrDefault(squadronId) : null, null, null);
    }

    private static string? ModuleKeyOf(BattleLogEntry entry, IReadOnlyDictionary<long, ShipState> startShips, LogLabels names)
    {
        if (entry.ModuleId == 0 || !startShips.TryGetValue(entry.ShipId, out ShipState? ship))
        {
            return null;
        }

        ModuleState? module = ship.Modules.FirstOrDefault(entry2 => entry2.ModuleId == entry.ModuleId);

        return module is null ? null : names.ModuleKeys.GetValueOrDefault(module.PartTypeId);
    }

    private static BattleShipViewDto ShipView(ShipState ship) =>
        new(
            ship.ShipId,
            ship.Position.X,
            ship.Position.Y,
            ship.Hull,
            ship.HullMax,
            ship.Armor,
            ship.ShieldNow,
            ship.Ammo,
            ship.Destroyed,
            ship.Left,
            ship.ArmorMax,
            ship.ShieldCapacity,
            ship.HullGroupId,
            ship.IsCarrier,
            ship.HoldDrones,
            Visibility.DetectionOf(ship),
            ship.Modules.Where(module => module.On && module.Integrity > 0 && module.Facts.Damage > 0).Select(module => module.Facts.Range).DefaultIfEmpty(0d).Max());
}
