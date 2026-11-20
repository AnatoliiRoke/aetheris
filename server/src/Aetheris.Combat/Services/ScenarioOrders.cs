using Aetheris.Combat.Engine;

namespace Aetheris.Combat.Services;

/// <summary>
/// Turns what a rule of a scenario asks for into the orders of the squadrons (task 00067).
/// </summary>
/// <remarks>
/// A scenario speaks of the squadrons of the formation. The battle has its own squadrons, made from those, so the caller
/// gives the match. An order written here keeps what the squadron already has (its route and its focus) and changes only
/// what the action names, so a rule never wipes an order the squadron was given.
/// </remarks>
public static class ScenarioOrders
{
    /// <summary>
    /// Builds the orders the actions ask for.
    /// </summary>
    /// <param name="actions">What the rules that fired ask for.</param>
    /// <param name="state">The state of the battle: the squadrons and the orders they have.</param>
    /// <param name="battleOfFormation">The squadron of the battle for every squadron of the formation of the fleet.</param>
    /// <returns>The orders, by the squadron of the battle.</returns>
    public static IReadOnlyDictionary<long, CombatOrderDocument> Documents(
        IReadOnlyList<ScenarioAction> actions,
        BattleState state,
        IReadOnlyDictionary<long, long> battleOfFormation)
    {
        ArgumentNullException.ThrowIfNull(actions);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(battleOfFormation);

        Dictionary<long, CombatOrderDocument> documents = [];

        foreach (ScenarioAction action in actions)
        {
            foreach (long formationSquadronId in action.SquadronIds)
            {
                if (!battleOfFormation.TryGetValue(formationSquadronId, out long battleSquadronId))
                {
                    continue;
                }

                SquadronState? squadron = state.Squadrons.FirstOrDefault(entry => entry.SquadronId == battleSquadronId);

                if (squadron is null)
                {
                    continue;
                }

                documents[battleSquadronId] = Apply(documents.GetValueOrDefault(battleSquadronId) ?? Keep(squadron), action);
            }
        }

        return documents;
    }

    /// <summary>
    /// Makes the squadrons of the enemy of a training battle go for the nearest ship of the other side and launch their drones (task 00074). The
    /// enemy of a training battle has nobody to give it orders, and the fields of the battles are wide, so without this the two sides would stand
    /// still out of sight of each other. A squadron that retreats keeps retreating.
    /// </summary>
    /// <param name="documents">The orders the scenario already gave.</param>
    /// <param name="state">The state at the start of the cycle.</param>
    /// <param name="sideId">The side of the enemy.</param>
    /// <param name="squadronIds">The squadrons of the enemy in the battle.</param>
    /// <returns>The orders with an advance added for every squadron that is not retreating.</returns>
    public static IReadOnlyDictionary<long, CombatOrderDocument> WithAdvance(
        IReadOnlyDictionary<long, CombatOrderDocument> documents,
        BattleState state,
        int sideId,
        IEnumerable<long> squadronIds)
    {
        ArgumentNullException.ThrowIfNull(documents);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(squadronIds);

        Dictionary<long, CombatOrderDocument> result = new(documents);
        List<ShipState> opponents = [.. state.Ships.Where(ship => ship.SideId != sideId && !ship.Destroyed && !ship.Left)];

        foreach (long squadronId in squadronIds)
        {
            SquadronState? squadron = state.Squadrons.FirstOrDefault(entry => entry.SquadronId == squadronId);
            CombatOrderDocument order = documents.GetValueOrDefault(squadronId) ?? (squadron is null ? null! : Keep(squadron));

            if (squadron is null || order.Retreat)
            {
                continue;
            }

            List<ShipState> members = [.. state.Ships.Where(ship => ship.SquadronId == squadronId && !ship.Destroyed && !ship.Left)];

            if (members.Count == 0)
            {
                continue;
            }

            double centerX = members.Average(ship => ship.Position.X);
            double centerY = members.Average(ship => ship.Position.Y);
            ShipState? target = opponents
                .OrderBy(ship => ((ship.Position.X - centerX) * (ship.Position.X - centerX)) + ((ship.Position.Y - centerY) * (ship.Position.Y - centerY)))
                .ThenBy(ship => ship.ShipId)
                .FirstOrDefault();

            result[squadronId] = order with
            {
                Route = target is null ? order.Route : [new RoutePointDocument(target.Position.X, target.Position.Y)],
                DroneCommand = members.Any(ship => ship.IsCarrier) ? DroneCommandLogics.Launch : order.DroneCommand,
            };
        }

        return result;
    }

    private static CombatOrderDocument Keep(SquadronState squadron) =>
        new(
            squadron.SquadronId,
            [.. squadron.Order.Route.Select(point => new RoutePointDocument(point.X, point.Y))],
            null,
            null,
            squadron.Order.FocusShipId,
            null,
            squadron.Order.Retreat,
            null,
            null);

    private static CombatOrderDocument Apply(CombatOrderDocument order, ScenarioAction action) => action.Logic switch
    {
        ScenarioActionLogics.RetreatFleet or ScenarioActionLogics.RetreatSquadron => order with { Retreat = true },
        ScenarioActionLogics.SetBehavior => order with { BehaviorCode = action.BehaviorCode },
        ScenarioActionLogics.SetTargetRule => order with { TargetRuleCode = action.TargetRuleCode },
        ScenarioActionLogics.LaunchDrones => order with { DroneCommand = DroneCommandLogics.Launch },
        ScenarioActionLogics.RecallDrones => order with { DroneCommand = DroneCommandLogics.Recall },
        _ => order,
    };
}
