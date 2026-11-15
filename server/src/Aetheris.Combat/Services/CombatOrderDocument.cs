using System.Text.Json.Serialization;

namespace Aetheris.Combat.Services;

/// <summary>
/// A point of the route of a squadron as the player writes it (task 00065).
/// </summary>
/// <param name="X">The first axis of the field.</param>
/// <param name="Y">The second axis of the field.</param>
public sealed record RoutePointDocument(
    [property: JsonPropertyName("x")] double X,
    [property: JsonPropertyName("y")] double Y);

/// <summary>
/// The order of a squadron for one cycle as the player writes it and the battle keeps it (task 00065).
/// </summary>
/// <param name="SquadronId">The squadron.</param>
/// <param name="Route">The points of the route, at most the setting allows; empty means stand.</param>
/// <param name="BehaviorCode">The neutral code of the behavior, or nothing to keep the one of the squadron.</param>
/// <param name="TargetRuleCode">The neutral code of the rule of the targets, or nothing to keep the one of the squadron.</param>
/// <param name="FocusShipId">The ship the squadron focuses on, or nothing.</param>
/// <param name="DroneCommand">The command of the drones, <c>launch</c> or <c>recall</c>, or nothing.</param>
/// <param name="Retreat">Whether the squadron leaves the field.</param>
/// <param name="DeployX">The place along the zone, in the deployment phase only.</param>
/// <param name="DeployY">The place in depth, in the deployment phase only.</param>
public sealed record CombatOrderDocument(
    [property: JsonPropertyName("squadron_id")] long SquadronId,
    [property: JsonPropertyName("route")] IReadOnlyList<RoutePointDocument>? Route,
    [property: JsonPropertyName("behavior_code")] string? BehaviorCode,
    [property: JsonPropertyName("target_rule_code")] string? TargetRuleCode,
    [property: JsonPropertyName("focus_ship_id")] long? FocusShipId,
    [property: JsonPropertyName("drone_command")] string? DroneCommand,
    [property: JsonPropertyName("retreat")] bool Retreat,
    [property: JsonPropertyName("deploy_x")] float? DeployX,
    [property: JsonPropertyName("deploy_y")] float? DeployY);
