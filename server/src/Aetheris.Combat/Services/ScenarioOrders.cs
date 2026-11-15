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
