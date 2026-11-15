using System.Text.Json.Serialization;

namespace Aetheris.Fleet.Api;

/// <summary>
/// The wanted share of the common stock of the hold that goes to a squadron (task 00071).
/// </summary>
/// <param name="Kind">One of the kinds of the stock: <c>drone</c> or <c>ammo</c>.</param>
/// <param name="PartTypeId">The part: a drone or a round.</param>
/// <param name="Share">The share of the stock, from zero to one.</param>
public sealed record BattleHoldShareDto(
    [property: JsonPropertyName("kind")] string Kind,
    [property: JsonPropertyName("part_type_id")] int PartTypeId,
    [property: JsonPropertyName("share")] float Share);

/// <summary>
/// A squadron of a battle formation (task 00071).
/// </summary>
/// <param name="Id">The squadron.</param>
/// <param name="Name">The name.</param>
/// <param name="BehaviorCode">The neutral code of the behavior.</param>
/// <param name="TargetRuleCode">The neutral code of the rule of the targets.</param>
/// <param name="DeployX">The share of the width of the deployment zone.</param>
/// <param name="DeployY">The share of the depth of the deployment zone. Zero is the own edge.</param>
/// <param name="ShipIds">The ships of the squadron.</param>
/// <param name="HoldShares">The wanted shares of the common hold.</param>
public sealed record BattleSquadronDto(
    long Id,
    string Name,
    string BehaviorCode,
    string TargetRuleCode,
    float DeployX,
    float DeployY,
    IReadOnlyList<long> ShipIds,
    IReadOnlyList<BattleHoldShareDto> HoldShares);

/// <summary>
/// A battle formation of a fleet (task 00071).
/// </summary>
/// <param name="Id">The formation.</param>
/// <param name="Name">The name.</param>
/// <param name="IsDefault">Whether a battle applies this formation on its own.</param>
/// <param name="Version">The version a save must quote.</param>
/// <param name="Squadrons">The squadrons, in their order.</param>
public sealed record BattleFormationDto(
    long Id,
    string Name,
    bool IsDefault,
    int Version,
    IReadOnlyList<BattleSquadronDto> Squadrons);

/// <summary>
/// The battle formations of a fleet with the limits the settings give (task 00071).
/// </summary>
/// <param name="FleetId">The fleet.</param>
/// <param name="FormationMax">How many formations a fleet may have.</param>
/// <param name="SquadronMax">How many squadrons a formation may have.</param>
/// <param name="Formations">The formations, in their order.</param>
/// <param name="Behaviors">The behaviors a squadron may have, with the keys of their names.</param>
/// <param name="TargetRules">The rules of the targets a squadron may have, with the keys of their names.</param>
public sealed record BattleFormationsViewDto(
    long FleetId,
    int FormationMax,
    int SquadronMax,
    IReadOnlyList<BattleFormationDto> Formations,
    IReadOnlyList<BattleReferenceItemDto> Behaviors,
    IReadOnlyList<BattleReferenceItemDto> TargetRules);

/// <summary>
/// A behavior or a rule of the targets a squadron may have (task 00071).
/// </summary>
/// <param name="Code">The neutral code.</param>
/// <param name="NameKey">The key of the name in the pack of the texts.</param>
public sealed record BattleReferenceItemDto(string Code, string NameKey);

/// <summary>
/// A squadron as a player writes it into a formation (task 00071). The identifiers are not sent:
/// a save replaces the whole content of the formation.
/// </summary>
/// <param name="Name">The name.</param>
/// <param name="BehaviorCode">The neutral code of the behavior.</param>
/// <param name="TargetRuleCode">The neutral code of the rule of the targets.</param>
/// <param name="DeployX">The share of the width of the deployment zone.</param>
/// <param name="DeployY">The share of the depth of the deployment zone.</param>
/// <param name="ShipIds">The ships of the squadron.</param>
/// <param name="HoldShares">The wanted shares of the common hold.</param>
public sealed record BattleSquadronInput(
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("behavior_code")] string? BehaviorCode,
    [property: JsonPropertyName("target_rule_code")] string? TargetRuleCode,
    [property: JsonPropertyName("deploy_x")] float DeployX,
    [property: JsonPropertyName("deploy_y")] float DeployY,
    [property: JsonPropertyName("ship_ids")] IReadOnlyList<long>? ShipIds,
    [property: JsonPropertyName("hold_shares")] IReadOnlyList<BattleHoldShareDto>? HoldShares);

/// <summary>
/// The content a save writes into a formation (task 00071).
/// </summary>
/// <param name="Name">The name of the formation.</param>
/// <param name="Squadrons">The squadrons.</param>
public sealed record SaveBattleFormationInput(
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("squadrons")] IReadOnlyList<BattleSquadronInput>? Squadrons);
