using Aetheris.Combat.Data.Entities;
using Aetheris.Combat.Engine;
using Aetheris.Core.Errors;
using CombatSettings = Aetheris.Combat.Configuration.CombatSettings;

namespace Aetheris.Combat.Services;

/// <summary>
/// Checks the orders a player gives to the squadrons of a battle (task 00065). It reads no database: the
/// caller brings the squadrons of the player, the state, the zone and the codes of the references.
/// </summary>
public static class OrderValidator
{
    /// <summary>The commands of the drones an order may give.</summary>
    private static readonly string[] DroneCommands = [DroneCommandLogics.Launch, DroneCommandLogics.Recall];

    /// <summary>
    /// Checks one order.
    /// </summary>
    /// <param name="order">The order.</param>
    /// <param name="ownSquadronIds">The squadrons of the player.</param>
    /// <param name="phase">The phase the battle is in: the place of a squadron is only set in <c>deploy</c>.</param>
    /// <param name="settings">The settings of the battles.</param>
    /// <param name="zone">The zone of the own side.</param>
    /// <param name="field">The field with its bodies.</param>
    /// <param name="visibleEnemies">The identifiers of the enemy ships the side sees.</param>
    /// <param name="behaviorCodes">The neutral codes of the behaviors.</param>
    /// <param name="targetRuleCodes">The neutral codes of the rules of the targets.</param>
    /// <exception cref="GameException">The order breaks a rule.</exception>
    public static void Validate(
        CombatOrderDocument order,
        IReadOnlySet<long> ownSquadronIds,
        string phase,
        CombatSettings settings,
        DeploymentZone zone,
        FieldState field,
        IReadOnlySet<long> visibleEnemies,
        IReadOnlySet<string> behaviorCodes,
        IReadOnlySet<string> targetRuleCodes)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(ownSquadronIds);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(zone);
        ArgumentNullException.ThrowIfNull(field);

        if (!ownSquadronIds.Contains(order.SquadronId))
        {
            throw new GameException(CombatErrorCodes.OrderInvalid, "The squadron is not a squadron of the player in this battle.");
        }

        IReadOnlyList<RoutePointDocument> route = order.Route ?? [];

        if (route.Count > settings.RoutePointsMax)
        {
            throw new GameException(CombatErrorCodes.OrderInvalid, "The route has more points than the settings allow.");
        }

        foreach (RoutePointDocument point in route)
        {
            Vec3 place = new(point.X, point.Y, 0);

            if (!double.IsFinite(point.X) || !double.IsFinite(point.Y) || point.X < 0 || point.Y < 0 || point.X > field.Width || point.Y > field.Height)
            {
                throw new GameException(CombatErrorCodes.OrderInvalid, "A point of the route is outside of the field.");
            }

            if (field.Objects.Any(body => body.Kind == FieldObjectKinds.Planet && Distance(place, body.Center) <= body.Radius))
            {
                throw new GameException(CombatErrorCodes.OrderInvalid, "A point of the route is on a planet.");
            }
        }

        if ((order.BehaviorCode is not null && !behaviorCodes.Contains(order.BehaviorCode))
            || (order.TargetRuleCode is not null && !targetRuleCodes.Contains(order.TargetRuleCode))
            || (order.DroneCommand is not null && !DroneCommands.Contains(order.DroneCommand, StringComparer.Ordinal)))
        {
            throw new GameException(CombatErrorCodes.OrderInvalid, "A behavior, a rule of the targets or a command of the drones does not exist.");
        }

        if (order.FocusShipId is { } focus && !visibleEnemies.Contains(focus))
        {
            throw new GameException(CombatErrorCodes.TargetNotVisible, "The ship of the focus is not visible to the side of the player.");
        }

        if (order.DeployX is not null || order.DeployY is not null)
        {
            if (phase != BattlePhases.Deploy)
            {
                throw new GameException(CombatErrorCodes.PhaseInvalid, "A squadron is placed only in the deployment phase.");
            }

            // The place of a squadron is two shares of the zone of its side, so it is inside the zone when both are shares.
            if (!InUnit(order.DeployX ?? 0f) || !InUnit(order.DeployY ?? 0f))
            {
                throw new GameException(CombatErrorCodes.OutsideZone, "The place of the squadron is outside of the zone of its side.");
            }
        }
    }

    private static bool InUnit(float value) => float.IsFinite(value) && value >= 0f && value <= 1f;

    private static double Distance(Vec3 first, Vec3 second)
    {
        double dx = first.X - second.X;
        double dy = first.Y - second.Y;

        return Math.Sqrt((dx * dx) + (dy * dy));
    }
}
