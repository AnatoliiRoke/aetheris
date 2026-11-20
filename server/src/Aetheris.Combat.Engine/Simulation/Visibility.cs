namespace Aetheris.Combat.Engine;

/// <summary>
/// The rules of what a side sees (task 00065). A ship sees as far as its best working detection times the
/// signature of the other ship; a field of asteroids cuts that reach; a planet on the line blocks it.
/// The segment run and the view of the players both read these rules from here, so there is one formula.
/// </summary>
public static class Visibility
{
    /// <summary>
    /// Counts how far an observer sees a target.
    /// </summary>
    /// <param name="detection">The detection of the observer.</param>
    /// <param name="signature">The signature of the target.</param>
    /// <param name="signatureCut">The share of the signature the target hides, from zero to one.</param>
    /// <param name="insideAsteroids">Whether the target stands inside a field of asteroids.</param>
    /// <param name="asteroidMultiplier">The multiplier of the reach inside a field of asteroids.</param>
    /// <param name="maskingDetection">The share of the plain reach at which the observer sees a masked ship; zero without a detector.</param>
    /// <returns>The reach, never below zero.</returns>
    public static double Reach(
        double detection,
        double signature,
        double signatureCut,
        bool insideAsteroids,
        double asteroidMultiplier,
        double maskingDetection = 0)
    {
        double plain = signature * (insideAsteroids ? asteroidMultiplier : 1);
        double factor = plain * (1 - signatureCut);

        // A detector of masking sees a masked ship at its own share of the plain reach, when that is farther than the masked reach.
        if (signatureCut > 0 && maskingDetection > 0)
        {
            factor = Math.Max(factor, plain * Math.Min(maskingDetection, 1));
        }

        if (factor < 0)
        {
            factor = 0;
        }

        return detection * factor;
    }

    /// <summary>
    /// Counts the cut of the signature of a ship from the masking devices that work. The strongest device gives its whole cut,
    /// every next one gives the stack factor times what the one before it gave, and the sum never goes past what the floor allows.
    /// A ship whose modules carry no cut keeps the cut the state states.
    /// </summary>
    /// <param name="ship">The ship.</param>
    /// <param name="settings">The settings of the engine.</param>
    /// <returns>The cut, from zero to one.</returns>
    public static double EffectiveCut(ShipState ship, CombatSettings settings)
    {
        ArgumentNullException.ThrowIfNull(ship);
        ArgumentNullException.ThrowIfNull(settings);

        List<double> cuts = [];

        foreach (ModuleState module in ship.Modules)
        {
            if (module.On && module.Integrity > 0 && module.Facts.SignatureCut > 0)
            {
                cuts.Add(module.Facts.SignatureCut);
            }
        }

        if (cuts.Count == 0)
        {
            return Math.Min(Math.Max(ship.SignatureCut, 0), 1);
        }

        cuts.Sort((left, right) => right.CompareTo(left));
        double total = 0;
        double weight = 1;

        foreach (double cut in cuts)
        {
            total += cut * weight;
            weight *= settings.MaskingStackFactor;
        }

        return Math.Min(Math.Max(total, 0), 1 - settings.MaskingFloorShare);
    }

    /// <summary>
    /// Gives the best share of the plain reach at which the working detectors of masking of a ship see a masked ship.
    /// </summary>
    /// <param name="ship">The ship.</param>
    /// <returns>The share, or zero when the ship has no working detector of masking.</returns>
    public static double MaskingDetectionOf(ShipState ship)
    {
        ArgumentNullException.ThrowIfNull(ship);

        double share = 0;

        foreach (ModuleState module in ship.Modules)
        {
            if (module.On && module.Integrity > 0 && module.Facts.MaskingDetection > share)
            {
                share = module.Facts.MaskingDetection;
            }
        }

        return share;
    }

    /// <summary>
    /// Gives the best detection of the working modules of a ship.
    /// </summary>
    /// <param name="ship">The ship.</param>
    /// <returns>The detection, or zero when the ship has no working detector.</returns>
    public static double DetectionOf(ShipState ship)
    {
        ArgumentNullException.ThrowIfNull(ship);

        double detection = 0;

        foreach (ModuleState module in ship.Modules)
        {
            if (module.On && module.Integrity > 0 && module.Facts.Detection > detection)
            {
                detection = module.Facts.Detection;
            }
        }

        return detection;
    }

    /// <summary>
    /// Tells whether a point lies inside a field of asteroids of the field.
    /// </summary>
    /// <param name="field">The field.</param>
    /// <param name="point">The point.</param>
    /// <returns><see langword="true"/> when it does.</returns>
    public static bool InsideAsteroids(FieldState field, Vec3 point)
    {
        ArgumentNullException.ThrowIfNull(field);

        foreach (FieldObject body in field.Objects)
        {
            if (body.Kind != FieldObjectKinds.AsteroidField)
            {
                continue;
            }

            double dx = point.X - body.Center.X;
            double dy = point.Y - body.Center.Y;
            double dz = point.Z - body.Center.Z;

            if (((dx * dx) + (dy * dy) + (dz * dz)) <= body.Radius * body.Radius)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Finds the enemy ships a side sees in a state.
    /// </summary>
    /// <param name="state">The state.</param>
    /// <param name="sideId">The side that looks.</param>
    /// <param name="settings">The settings of the engine.</param>
    /// <returns>The identifiers of the enemy ships the side sees.</returns>
    public static HashSet<long> EnemiesSeenBy(BattleState state, int sideId, CombatSettings settings)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(settings);

        List<(ShipState Ship, double Detection, double Masking)> watchers = [];

        foreach (ShipState ship in state.Ships)
        {
            if (ship.SideId != sideId || ship.Destroyed || ship.Left)
            {
                continue;
            }

            double detection = DetectionOf(ship);

            if (detection > 0)
            {
                watchers.Add((ship, detection, MaskingDetectionOf(ship)));
            }
        }

        HashSet<long> seen = [];

        foreach (ShipState target in state.Ships)
        {
            if (target.SideId == sideId || target.Destroyed || target.Left)
            {
                continue;
            }

            bool insideAsteroids = InsideAsteroids(state.Field, target.Position);
            double targetCut = EffectiveCut(target, settings);

            foreach ((ShipState watcher, double detection, double masking) in watchers)
            {
                double reach = Reach(detection, target.Signature, targetCut, insideAsteroids, settings.AsteroidDetectionMultiplier, masking);
                double dx = watcher.Position.X - target.Position.X;
                double dy = watcher.Position.Y - target.Position.Y;
                double dz = watcher.Position.Z - target.Position.Z;

                if (((dx * dx) + (dy * dy) + (dz * dz)) <= reach * reach && !PlanetBlocks(state.Field, watcher.Position, target.Position))
                {
                    seen.Add(target.ShipId);

                    break;
                }
            }
        }

        return seen;
    }

    /// <summary>
    /// Finds the enemy drones a side sees in a state. A drone that sits on the armor of its carrier is not a separate object
    /// of the field, so it is seen with its carrier and not listed here.
    /// </summary>
    /// <param name="state">The state.</param>
    /// <param name="sideId">The side that looks.</param>
    /// <param name="settings">The settings of the engine.</param>
    /// <returns>The identifiers of the enemy drones the side sees.</returns>
    public static HashSet<long> EnemyDronesSeenBy(BattleState state, int sideId, CombatSettings settings)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(settings);

        List<(ShipState Ship, double Detection)> watchers = [];

        foreach (ShipState ship in state.Ships)
        {
            if (ship.SideId != sideId || ship.Destroyed || ship.Left)
            {
                continue;
            }

            double detection = DetectionOf(ship);

            if (detection > 0)
            {
                watchers.Add((ship, detection));
            }
        }

        HashSet<long> seen = [];

        foreach (DroneState drone in state.Drones)
        {
            if (drone.SideId == sideId || drone.Destroyed || drone.OnArmor)
            {
                continue;
            }

            bool insideAsteroids = InsideAsteroids(state.Field, drone.Position);

            foreach ((ShipState watcher, double detection) in watchers)
            {
                double reach = Reach(detection, drone.Signature, 0, insideAsteroids, settings.AsteroidDetectionMultiplier);
                double dx = watcher.Position.X - drone.Position.X;
                double dy = watcher.Position.Y - drone.Position.Y;
                double dz = watcher.Position.Z - drone.Position.Z;

                if (((dx * dx) + (dy * dy) + (dz * dz)) <= reach * reach && !PlanetBlocks(state.Field, watcher.Position, drone.Position))
                {
                    seen.Add(drone.DroneId);

                    break;
                }
            }
        }

        return seen;
    }

    private static bool PlanetBlocks(FieldState field, Vec3 from, Vec3 to)
    {
        foreach (FieldObject body in field.Objects)
        {
            if (body.Kind == FieldObjectKinds.Planet && LineOfSight.Blocks(from, to, body.Center, body.Radius))
            {
                return true;
            }
        }

        return false;
    }
}
