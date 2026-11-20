using System.Text.Json.Serialization;
using Aetheris.Combat.Services;

namespace Aetheris.Combat.Api;

/// <summary>
/// A weapon of a project with the rounds it takes (task 00074).
/// </summary>
/// <param name="PartTypeId">The weapon.</param>
/// <param name="NameKey">The key of its name.</param>
/// <param name="Count">How many of them one ship carries.</param>
/// <param name="Magazine">How many rounds the magazine of one weapon holds.</param>
/// <param name="AmmunitionIds">The rounds the weapon takes.</param>
public sealed record TrainingWeaponDto(
    [property: JsonPropertyName("part_type_id")] int PartTypeId,
    [property: JsonPropertyName("name_key")] string NameKey,
    [property: JsonPropertyName("count")] long Count,
    [property: JsonPropertyName("magazine")] double Magazine,
    [property: JsonPropertyName("ammunition_ids")] IReadOnlyList<int> AmmunitionIds);

/// <summary>
/// A project of the player that a training battle may take (task 00074).
/// </summary>
/// <param name="DesignId">The project.</param>
/// <param name="Name">The name the player gave to it.</param>
/// <param name="HullNameKey">The key of the name of the hull.</param>
/// <param name="ClassNameKey">The key of the name of the class of the hull.</param>
/// <param name="HoldCapacity">The room of the hold of one ship, in tonnes.</param>
/// <param name="AmmunitionIds">The rounds the weapons of the project take.</param>
/// <param name="Weapons">The weapons of the project that take rounds, with the rounds each takes.</param>
public sealed record TrainingDesignDto(
    [property: JsonPropertyName("design_id")] long DesignId,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("hull_name_key")] string HullNameKey,
    [property: JsonPropertyName("class_name_key")] string ClassNameKey,
    [property: JsonPropertyName("hold_capacity")] long HoldCapacity,
    [property: JsonPropertyName("ammunition_ids")] IReadOnlyList<int> AmmunitionIds,
    [property: JsonPropertyName("weapons")] IReadOnlyList<TrainingWeaponDto> Weapons);

/// <summary>
/// A round or a drone a hold may carry.
/// </summary>
/// <param name="PartTypeId">The round or the drone.</param>
/// <param name="NameKey">The key of its name.</param>
/// <param name="Weight">What one weighs, in tonnes; a round weighs nothing in a hold.</param>
public sealed record TrainingPartDto(
    [property: JsonPropertyName("part_type_id")] int PartTypeId,
    [property: JsonPropertyName("name_key")] string NameKey,
    [property: JsonPropertyName("weight")] double Weight);

/// <summary>
/// The training session of the player with what he asked for and, after the battle, its summary (task 00074).
/// </summary>
/// <param name="BattleId">The battle of the session.</param>
/// <param name="State">The state, <c>active</c> or <c>finished</c>.</param>
/// <param name="Seed">The seed of the chance the enemy was made from.</param>
/// <param name="ExpiresAt">When an untouched session is removed.</param>
/// <param name="Setup">What the player asked for.</param>
/// <param name="Summary">The summary of the battle, or <see langword="null"/> while it is fought.</param>
public sealed record TrainingSessionDto(
    [property: JsonPropertyName("battle_id")] long? BattleId,
    [property: JsonPropertyName("state")] string State,
    [property: JsonPropertyName("seed")] long Seed,
    [property: JsonPropertyName("expires_at")] DateTimeOffset ExpiresAt,
    [property: JsonPropertyName("setup")] TrainingSetup Setup,
    [property: JsonPropertyName("summary")] TrainingSummary? Summary);

/// <summary>
/// What the screen of the training needs: the projects the player may take, the rounds and the drones, the limits and the last session.
/// </summary>
/// <param name="Designs">The projects of the player.</param>
/// <param name="Ammunition">The rounds of the catalog.</param>
/// <param name="Drones">The drones of the catalog.</param>
/// <param name="ShipMax">The most ships a side may have.</param>
/// <param name="SquadronMax">The most squadrons a formation may have.</param>
/// <param name="Session">The last session of the player, or <see langword="null"/>.</param>
public sealed record TrainingOverviewDto(
    [property: JsonPropertyName("designs")] IReadOnlyList<TrainingDesignDto> Designs,
    [property: JsonPropertyName("ammunition")] IReadOnlyList<TrainingPartDto> Ammunition,
    [property: JsonPropertyName("drones")] IReadOnlyList<TrainingPartDto> Drones,
    [property: JsonPropertyName("ship_max")] int ShipMax,
    [property: JsonPropertyName("squadron_max")] int SquadronMax,
    [property: JsonPropertyName("session")] TrainingSessionDto? Session);

/// <summary>
/// The battle a start or a repeat made.
/// </summary>
/// <param name="BattleId">The battle.</param>
public sealed record TrainingStartedDto([property: JsonPropertyName("battle_id")] long BattleId);
