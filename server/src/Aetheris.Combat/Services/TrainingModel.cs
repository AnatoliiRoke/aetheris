using System.Text.Json;
using System.Text.Json.Serialization;
using Aetheris.Fleet.Api;

namespace Aetheris.Combat.Services;

/// <summary>
/// The identifiers of the fleets, ships and formations of a training battle (task 00074). They are negative and made from the identifier of
/// the session, so they never meet the identifiers of the real rows, and a negative identifier alone tells which session it belongs to.
/// </summary>
public static class TrainingIds
{
    /// <summary>The room for the ships of one session: the settings keep every side below it.</summary>
    public const long ShipStride = 1L << 20;

    /// <summary>The room for the stacks of one ship: a project has far fewer stacks.</summary>
    public const long ModuleStride = 1_000L;

    /// <summary>The room for the fleets of one session: the player and the enemy.</summary>
    public const long FleetStride = 4L;

    /// <summary>The room for the formations and the squadrons of the formations of one session.</summary>
    public const long FormationStride = 1L << 20;

    /// <summary>The sector of a training battle: it is fought outside the galaxy.</summary>
    public const int Sector = 0;

    /// <summary>The place of the fleet of the player among the fleets of a session.</summary>
    public const long PlayerFleetSlot = 1;

    /// <summary>The place of the fleet of the enemy among the fleets of a session.</summary>
    public const long EnemyFleetSlot = 2;

    /// <summary>The start of the name of the player the enemy is given, so it never meets a real account.</summary>
    public const string EnemyPlayerPrefix = "training-enemy:";

    /// <summary>
    /// Tells whether an identifier of a fleet or a ship belongs to a training battle.
    /// </summary>
    /// <param name="id">The identifier.</param>
    /// <returns><see langword="true"/> for a negative identifier.</returns>
    public static bool IsTraining(long id) => id < 0;

    /// <summary>The identifier of a ship of a session; the index counts from one.</summary>
    public static long ShipId(long sessionId, int index) => -((sessionId * ShipStride) + index);

    /// <summary>The identifier of a fleet of a session.</summary>
    public static long FleetId(long sessionId, long slot) => -((sessionId * FleetStride) + slot);

    /// <summary>The identifier of a formation or of a squadron of a formation of a session; the index counts from one.</summary>
    public static long FormationId(long sessionId, int index) => -((sessionId * FormationStride) + index);

    /// <summary>The identifier of a stack of parts of a ship: the ship counts from one, the stack is its place in the project.</summary>
    public static long ModuleId(int shipIndex, long stack) => (shipIndex * ModuleStride) + stack;

    /// <summary>The session of a ship.</summary>
    public static long SessionOfShip(long shipId) => -shipId / ShipStride;

    /// <summary>The session of a fleet.</summary>
    public static long SessionOfFleet(long fleetId) => -fleetId / FleetStride;

    /// <summary>The name of the player that is the enemy of a session.</summary>
    public static string EnemyPlayerId(long sessionId) => EnemyPlayerPrefix + sessionId.ToString(System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>The kinds of the stock a training hold holds.</summary>
public static class TrainingHoldKinds
{
    /// <summary>Rounds for the weapons.</summary>
    public const string Ammo = "ammo";

    /// <summary>Drones of the carriers.</summary>
    public const string Drone = "drone";
}

/// <summary>Some ships of one project.</summary>
/// <param name="DesignId">The project.</param>
/// <param name="Count">How many ships.</param>
public sealed record TrainingShipLine(
    [property: JsonPropertyName("design_id")] long DesignId,
    [property: JsonPropertyName("count")] int Count);

/// <summary>Some of one kind of stock in the common hold of a fleet.</summary>
/// <param name="Kind">One of <see cref="TrainingHoldKinds"/>.</param>
/// <param name="PartTypeId">The round or the drone.</param>
/// <param name="Quantity">How many.</param>
public sealed record TrainingHoldLine(
    [property: JsonPropertyName("kind")] string Kind,
    [property: JsonPropertyName("part_type_id")] int PartTypeId,
    [property: JsonPropertyName("quantity")] long Quantity);

/// <summary>A squadron of the formation of the player, as the player set it up.</summary>
/// <param name="Name">The name; empty for the default one.</param>
/// <param name="BehaviorCode">The neutral code of the behavior.</param>
/// <param name="TargetRuleCode">The neutral code of the rule of the targets.</param>
/// <param name="DeployX">The place along the zone, from zero to one.</param>
/// <param name="DeployY">The place in depth, from zero to one.</param>
/// <param name="Ships">The ships of the squadron, by project.</param>
/// <param name="HoldShares">The wanted shares of the common hold.</param>
public sealed record TrainingSquadronSetup(
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("behavior_code")] string BehaviorCode,
    [property: JsonPropertyName("target_rule_code")] string TargetRuleCode,
    [property: JsonPropertyName("deploy_x")] float DeployX,
    [property: JsonPropertyName("deploy_y")] float DeployY,
    [property: JsonPropertyName("ships")] IReadOnlyList<TrainingShipLine> Ships,
    [property: JsonPropertyName("hold_shares")] IReadOnlyList<BattleHoldShareDto>? HoldShares);

/// <summary>What the player set up for his own side.</summary>
/// <param name="Ships">The ships, by project.</param>
/// <param name="Hold">The stock of the common hold.</param>
/// <param name="Squadrons">The squadrons of the formation, or <see langword="null"/> for one squadron with every ship.</param>
public sealed record TrainingPlayerSetup(
    [property: JsonPropertyName("ships")] IReadOnlyList<TrainingShipLine> Ships,
    [property: JsonPropertyName("hold")] IReadOnlyList<TrainingHoldLine>? Hold,
    [property: JsonPropertyName("squadrons")] IReadOnlyList<TrainingSquadronSetup>? Squadrons);

/// <summary>What the player set up for the enemy: only how many ships; the rest is made by chance.</summary>
/// <param name="Ships">The ships, by project, or <see langword="null"/> with <paramref name="Mirror"/>.</param>
/// <param name="Mirror">Whether the enemy has the same ships as the player.</param>
/// <param name="Seed">The seed of the chance, or <see langword="null"/> for a new one.</param>
public sealed record TrainingEnemySetup(
    [property: JsonPropertyName("ships")] IReadOnlyList<TrainingShipLine>? Ships,
    [property: JsonPropertyName("mirror")] bool Mirror,
    [property: JsonPropertyName("seed")] long? Seed);

/// <summary>What the player asked for.</summary>
/// <param name="Player">His own side.</param>
/// <param name="Enemy">The enemy.</param>
public sealed record TrainingSetup(
    [property: JsonPropertyName("player")] TrainingPlayerSetup Player,
    [property: JsonPropertyName("enemy")] TrainingEnemySetup Enemy);

/// <summary>A project that has ships in a session, with its name and class for the summary.</summary>
/// <param name="DesignId">The project.</param>
/// <param name="Name">The name.</param>
/// <param name="ClassNameKey">The key of the name of the class of the hull.</param>
public sealed record TrainingDesignInfo(long DesignId, string Name, string ClassNameKey);

/// <summary>The fleet of a side of a session with what a battle reads about a fleet.</summary>
/// <param name="Fleet">The fleet and its ships.</param>
/// <param name="Ships">The ships.</param>
/// <param name="Formations">The formations; the first is the default one.</param>
/// <param name="Hold">The hold.</param>
public sealed record TrainingFleetData(
    BattleFleetDto Fleet,
    IReadOnlyList<BattleShipDto> Ships,
    IReadOnlyList<BattleFormationDto> Formations,
    BattleHoldDto Hold);

/// <summary>Everything a session made from its setup.</summary>
/// <param name="Fleets">The fleets of the two sides.</param>
/// <param name="Designs">The projects that are in them.</param>
public sealed record TrainingSnapshot(IReadOnlyList<TrainingFleetData> Fleets, IReadOnlyList<TrainingDesignInfo> Designs);

/// <summary>How many ships of a project a side had and what became of them.</summary>
/// <param name="DesignId">The project.</param>
/// <param name="Name">The name.</param>
/// <param name="ClassNameKey">The key of the name of the class.</param>
/// <param name="Total">How many ships.</param>
/// <param name="Lost">How many are destroyed.</param>
/// <param name="Left">How many left the battle alive.</param>
/// <param name="Damaged">How many stayed with damage.</param>
public sealed record TrainingSummaryLine(
    [property: JsonPropertyName("design_id")] long DesignId,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("class_name_key")] string ClassNameKey,
    [property: JsonPropertyName("total")] int Total,
    [property: JsonPropertyName("lost")] int Lost,
    [property: JsonPropertyName("left")] int Left,
    [property: JsonPropertyName("damaged")] int Damaged);

/// <summary>The summary of a finished training battle, for the player; it is nowhere else.</summary>
/// <param name="Result">The result for the player: <c>victory</c>, <c>defeat</c> or <c>draw</c>.</param>
/// <param name="Cycles">How many cycles the battle lasted.</param>
/// <param name="MaxCycles">The most cycles a battle may last.</param>
/// <param name="Player">The ships of the player.</param>
/// <param name="Enemy">The ships of the enemy.</param>
public sealed record TrainingSummary(
    [property: JsonPropertyName("result")] string Result,
    [property: JsonPropertyName("cycles")] int Cycles,
    [property: JsonPropertyName("max_cycles")] int MaxCycles,
    [property: JsonPropertyName("player")] IReadOnlyList<TrainingSummaryLine> Player,
    [property: JsonPropertyName("enemy")] IReadOnlyList<TrainingSummaryLine> Enemy);

/// <summary>The documents of a session are plain documents in the column.</summary>
public static class TrainingJson
{
    /// <summary>Gets the options the documents are written and read with.</summary>
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };
}
