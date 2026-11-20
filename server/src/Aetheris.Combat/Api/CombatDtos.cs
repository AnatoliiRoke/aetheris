namespace Aetheris.Combat.Api;

/// <summary>A battle the player has a fleet in (task 00065).</summary>
/// <param name="BattleId">The battle.</param>
/// <param name="Phase">The phase: <c>deploy</c>, <c>orders</c> or <c>finished</c>.</param>
/// <param name="Cycle">The cycle.</param>
/// <param name="PhaseEndsAt">The moment the phase ends, in game time.</param>
/// <param name="SectorId">The sector of the battle.</param>
/// <param name="MyFleetIds">The fleets of the player that fight in the battle.</param>
/// <param name="IsTraining">Whether the battle is a training battle: nothing it does reaches the game.</param>
public sealed record ActiveBattleDto(
    long BattleId,
    string Phase,
    int Cycle,
    DateTimeOffset PhaseEndsAt,
    int SectorId,
    IReadOnlyList<long> MyFleetIds,
    bool IsTraining = false);

/// <summary>A zone of the field.</summary>
/// <param name="Edge">The edge the zone lies at.</param>
/// <param name="MinX">The left edge.</param>
/// <param name="MinY">The lower edge.</param>
/// <param name="MaxX">The right edge.</param>
/// <param name="MaxY">The upper edge.</param>
public sealed record BattleZoneDto(string Edge, double MinX, double MinY, double MaxX, double MaxY);

/// <summary>A body on the field.</summary>
/// <param name="Kind">The kind, <c>planet</c> or <c>asteroid_field</c>.</param>
/// <param name="X">The first axis of the center.</param>
/// <param name="Y">The second axis of the center.</param>
/// <param name="Radius">The radius.</param>
public sealed record BattleFieldObjectDto(string Kind, double X, double Y, double Radius);

/// <summary>The field of the battle.</summary>
/// <param name="Width">The width.</param>
/// <param name="Height">The height.</param>
/// <param name="Objects">The bodies on it.</param>
public sealed record BattleFieldDto(double Width, double Height, IReadOnlyList<BattleFieldObjectDto> Objects);

/// <summary>One of the player's own ships.</summary>
/// <param name="Id">The ship.</param>
/// <param name="X">The first axis.</param>
/// <param name="Y">The second axis.</param>
/// <param name="Hull">The hull that is left.</param>
/// <param name="HullMax">The hull the ship had.</param>
/// <param name="Armor">The armor that is left.</param>
/// <param name="Shield">The shield that is left.</param>
/// <param name="Ammo">The rounds the ship carries, by part.</param>
/// <param name="Destroyed">Whether the ship is destroyed.</param>
/// <param name="Left">Whether the ship has left the field.</param>
/// <param name="ArmorMax">The armor the ship had.</param>
/// <param name="ShieldMax">The shield the ship holds at most.</param>
/// <param name="HullGroupId">The group of the hull (the class of the ship).</param>
/// <param name="IsCarrier">Whether the ship carries drones.</param>
/// <param name="Drones">The drones the ship carries, by part.</param>
/// <param name="RadarRange">The detection of the best working radar of the ship; the reach on a target of the full signature.</param>
/// <param name="WeaponRange">The range of the longest weapon that works.</param>
public sealed record BattleShipViewDto(
    long Id,
    double X,
    double Y,
    double Hull,
    double HullMax,
    double Armor,
    double Shield,
    IReadOnlyDictionary<int, int> Ammo,
    bool Destroyed,
    bool Left,
    double ArmorMax,
    double ShieldMax,
    int HullGroupId,
    bool IsCarrier,
    IReadOnlyDictionary<int, int> Drones,
    double RadarRange,
    double WeaponRange);

/// <summary>One of the player's own squadrons.</summary>
/// <param name="Id">The squadron.</param>
/// <param name="Name">The name.</param>
/// <param name="FleetId">The fleet it comes from.</param>
/// <param name="ShipIds">The ships.</param>
/// <param name="BehaviorCode">The neutral code of the behavior.</param>
/// <param name="TargetRuleCode">The neutral code of the rule of the targets.</param>
/// <param name="Order">The order given for this cycle, or nothing.</param>
/// <param name="DeployX">The place along the zone.</param>
/// <param name="DeployY">The place in depth.</param>
/// <param name="Ships">The ships with their state.</param>
public sealed record BattleSquadronViewDto(
    long Id,
    string Name,
    long FleetId,
    IReadOnlyList<long> ShipIds,
    string BehaviorCode,
    string TargetRuleCode,
    Aetheris.Combat.Services.CombatOrderDocument? Order,
    float DeployX,
    float DeployY,
    IReadOnlyList<BattleShipViewDto> Ships);

/// <summary>An enemy ship the player sees.</summary>
/// <param name="ShipId">The ship.</param>
/// <param name="X">The first axis.</param>
/// <param name="Y">The second axis.</param>
/// <param name="HullGroupId">The group of the hull: the class of the target.</param>
/// <param name="LastSeenCycle">The cycle the ship was seen in.</param>
public sealed record VisibleEnemyDto(long ShipId, double X, double Y, int HullGroupId, int LastSeenCycle);

/// <summary>A formation a fleet may switch to.</summary>
/// <param name="Id">The formation.</param>
/// <param name="Name">The name.</param>
/// <param name="IsDefault">Whether it is the default one.</param>
public sealed record BattleFormationItemDto(long Id, string Name, bool IsDefault);

/// <summary>The formations of one fleet of the player.</summary>
/// <param name="FleetId">The fleet.</param>
/// <param name="Items">The formations.</param>
public sealed record BattleFleetFormationsDto(long FleetId, IReadOnlyList<BattleFormationItemDto> Items);

/// <summary>The battle as one side sees it: its own ships and what it sees of the enemy, nothing else (task 00065).</summary>
/// <param name="BattleId">The battle.</param>
/// <param name="Phase">The phase.</param>
/// <param name="Cycle">The cycle.</param>
/// <param name="MaxCycles">The limit of the cycles.</param>
/// <param name="PhaseEndsAt">The moment the phase ends.</param>
/// <param name="Field">The field.</param>
/// <param name="MyZone">The zone the own side deploys in.</param>
/// <param name="MySquadrons">The squadrons of the player.</param>
/// <param name="VisibleEnemies">The enemy ships the side sees now.</param>
/// <param name="Formations">The formations of the fleets of the player.</param>
/// <param name="Ready">Whether every fleet of the player said it is ready.</param>
/// <param name="MyRole">The role of the side: <c>attacker</c> or <c>defender</c>.</param>
/// <param name="IsTraining">Whether the battle is a training battle: nothing it does reaches the game.</param>
public sealed record BattleViewDto(
    long BattleId,
    string Phase,
    int Cycle,
    int MaxCycles,
    DateTimeOffset PhaseEndsAt,
    BattleFieldDto Field,
    BattleZoneDto MyZone,
    IReadOnlyList<BattleSquadronViewDto> MySquadrons,
    IReadOnlyList<VisibleEnemyDto> VisibleEnemies,
    IReadOnlyList<BattleFleetFormationsDto> Formations,
    bool Ready,
    string MyRole,
    bool IsTraining = false);

/// <summary>A track of a squadron.</summary>
/// <param name="SquadronId">The squadron.</param>
/// <param name="Points">The points, in order.</param>
public sealed record BattleTrackDto(long SquadronId, IReadOnlyList<RoutePointDto> Points);

/// <summary>A point of a track.</summary>
/// <param name="X">The first axis.</param>
/// <param name="Y">The second axis.</param>
public sealed record RoutePointDto(double X, double Y);

/// <summary>A line of the log of a segment as the side may read it.</summary>
/// <param name="Tick">The tick.</param>
/// <param name="Type">The type of the line.</param>
/// <param name="ShipId">The ship it is about.</param>
/// <param name="Shots">How many shots.</param>
/// <param name="Hits">How many hits.</param>
/// <param name="Ship">Who the ship of the line is.</param>
/// <param name="From">The squadron that fired, for a summary of the fire.</param>
/// <param name="To">The squadron that was fired at, for a summary of the fire.</param>
/// <param name="ModuleNameKey">The key of the name of the module that was lost.</param>
public sealed record BattleLogLineDto(
    int Tick,
    string Type,
    long ShipId,
    int Shots,
    int Hits,
    BattleLogActorDto? Ship = null,
    BattleLogActorDto? From = null,
    BattleLogActorDto? To = null,
    string? ModuleNameKey = null);

/// <summary>
/// Who a line of the log is about: the squadron and, for an own ship, the project, so the player reads «Levyathan · Squadron 2» and not a number (task 00074).
/// The name of a squadron and the project of a ship of the other side are never told.
/// </summary>
/// <param name="Own">Whether it is of the side of the player.</param>
/// <param name="SquadronId">The squadron.</param>
/// <param name="SquadronNumber">The place of the squadron among the squadrons of its side, from one.</param>
/// <param name="SquadronName">The name the player gave to his squadron, or <see langword="null"/>.</param>
/// <param name="ProjectName">The name of the project of an own ship, or <see langword="null"/>.</param>
/// <param name="ClassNameKey">The key of the name of the class of the hull, or <see langword="null"/>.</param>
public sealed record BattleLogActorDto(bool Own, long SquadronId, int SquadronNumber, string? SquadronName, string? ProjectName, string? ClassNameKey);

/// <summary>What a segment did, filtered for one side (task 00065).</summary>
/// <param name="Cycle">The cycle.</param>
/// <param name="PositionsBefore">The own ships at the start of the segment.</param>
/// <param name="PositionsAfter">The own ships at the end of the segment.</param>
/// <param name="MyTracks">The tracks of the own squadrons.</param>
/// <param name="EnemyTracks">The tracks of the enemy squadrons: only the points where they were seen.</param>
/// <param name="Log">The lines of the log that are about what the side saw.</param>
/// <param name="Outcome">How the segment ended.</param>
public sealed record BattleSegmentDto(
    int Cycle,
    IReadOnlyList<BattleShipViewDto> PositionsBefore,
    IReadOnlyList<BattleShipViewDto> PositionsAfter,
    IReadOnlyList<BattleTrackDto> MyTracks,
    IReadOnlyList<BattleTrackDto> EnemyTracks,
    IReadOnlyList<BattleLogLineDto> Log,
    string Outcome);
