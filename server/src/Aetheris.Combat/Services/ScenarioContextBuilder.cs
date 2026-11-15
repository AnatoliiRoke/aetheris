using Aetheris.Combat.Engine;
using EngineSettings = Aetheris.Combat.Engine.CombatSettings;

namespace Aetheris.Combat.Services;

/// <summary>
/// Counts what the rules of a scenario look at, from the state of a battle and the side of a fleet (task 00067).
/// </summary>
/// <remarks>
/// The force of a side is the damage it can do per second times a weight, plus the shield, the armor and the hull it has
/// left times another weight; both weights are settings. The force of the enemy counts only the ships that the side sees, so
/// what is hidden never decides a rule.
/// </remarks>
public static class ScenarioContextBuilder
{
    private const double Hundred = 100d;

    /// <summary>
    /// Builds the context of one side.
    /// </summary>
    /// <param name="state">The state at the start of the phase.</param>
    /// <param name="sideId">The side of the fleet.</param>
    /// <param name="formationOfSquadron">The squadrons of the fleet in the battle, each with the squadron of the formation it was made from. The rules speak of the squadrons of the formation, so the context is counted by them.</param>
    /// <param name="engine">The settings of the engine: the weights of the force and the rules of the sight.</param>
    /// <returns>The context.</returns>
    public static ScenarioContext Build(
        BattleState state,
        int sideId,
        IReadOnlyDictionary<long, long> formationOfSquadron,
        EngineSettings engine)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(formationOfSquadron);
        ArgumentNullException.ThrowIfNull(engine);

        HashSet<long> seen = Visibility.EnemiesSeenBy(state, sideId, engine);
        HashSet<long> seenDrones = Visibility.EnemyDronesSeenBy(state, sideId, engine);
        double own = 0;
        double enemy = 0;
        int ownShips = 0;
        int ownLost = 0;
        bool carriers = false;

        foreach (ShipState ship in state.Ships)
        {
            if (ship.SideId == sideId)
            {
                ownShips++;

                if (ship.Destroyed)
                {
                    ownLost++;
                }
                else if (!ship.Left)
                {
                    own += ForceOf(ship, engine);
                }

                continue;
            }

            if (!ship.Destroyed && !ship.Left && seen.Contains(ship.ShipId))
            {
                enemy += ForceOf(ship, engine);
                carriers |= ship.IsCarrier;
            }
        }

        Dictionary<long, double> shields = [];

        foreach ((long squadronId, long formationSquadronId) in formationOfSquadron)
        {
            double capacity = 0;
            double now = 0;

            foreach (ShipState ship in state.Ships.Where(entry => entry.SquadronId == squadronId && !entry.Destroyed && !entry.Left))
            {
                capacity += ship.ShieldCapacity;
                now += ship.ShieldNow;
            }

            if (capacity > 0)
            {
                shields[formationSquadronId] = now / capacity * Hundred;
            }
        }

        return new ScenarioContext(
            enemy > 0 ? own / enemy : double.PositiveInfinity,
            ownShips == 0 ? 0 : (double)ownLost / ownShips * Hundred,
            state.Cycle,
            carriers,
            seenDrones.Count > 0,
            shields);
    }

    /// <summary>
    /// The force of one ship: what its working weapons do in a second and what it has left to lose.
    /// </summary>
    /// <param name="ship">The ship.</param>
    /// <param name="engine">The settings of the engine.</param>
    /// <returns>The force.</returns>
    public static double ForceOf(ShipState ship, EngineSettings engine)
    {
        ArgumentNullException.ThrowIfNull(ship);
        ArgumentNullException.ThrowIfNull(engine);

        double damage = ship.Modules
            .Where(module => module.On && module.Integrity > 0 && module.Facts.Damage > 0 && module.Facts.Rate > 0)
            .Sum(module => module.Facts.Damage * module.Facts.Rate);

        return (damage * engine.ForceDamageWeight) + ((ship.ShieldNow + ship.Armor + ship.Hull) * engine.ForceDefenseWeight);
    }
}
