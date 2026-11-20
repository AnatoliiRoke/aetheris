using System.Text.Json;
using Aetheris.Core.Errors;
using Aetheris.Fleet.Api;
using Aetheris.Production.Api;

namespace Aetheris.Combat.Services;

/// <summary>
/// A rule of a scenario as it is kept in a row: by the neutral codes of its condition and action (task 00074).
/// </summary>
/// <param name="Position">The place of the rule, from one.</param>
/// <param name="ConditionCode">The neutral code of the condition.</param>
/// <param name="Operator">The comparison.</param>
/// <param name="Value">The number the condition is compared with.</param>
/// <param name="ActionCode">The neutral code of the action.</param>
/// <param name="ActionParamsJson">The parameters of the action, as a document.</param>
public sealed record TrainingRuleRow(int Position, string ConditionCode, string Operator, double Value, string ActionCode, string ActionParamsJson);

/// <summary>
/// A ready scenario of the references, as the chance of the training enemy picks from them (task 00074).
/// </summary>
/// <param name="Code">The neutral code of the template.</param>
/// <param name="Rules">The rules of the template.</param>
public sealed record TrainingTemplate(string Code, IReadOnlyList<TrainingRuleRow> Rules);

/// <summary>
/// What the builder of a training session reads from the references of the game.
/// </summary>
/// <param name="Designs">The projects of the player, by identifier.</param>
/// <param name="Catalog">The catalog of the ships.</param>
/// <param name="BehaviorCodes">The behaviors that are not archived, in the order of the administrator.</param>
/// <param name="TargetRuleCodes">The rules of the targets that are not archived, in the order of the administrator.</param>
/// <param name="Templates">The templates of the scenarios.</param>
/// <param name="CycleConditionCode">The neutral code of the condition on the number of the cycle.</param>
/// <param name="ApplyFormationActionCode">The neutral code of the action that applies a formation.</param>
/// <param name="ShipMax">The most ships a side may have.</param>
/// <param name="SquadronMax">The most squadrons a formation may have.</param>
/// <param name="EnemyFormationMax">The most formations the enemy gets by chance.</param>
/// <param name="EnemyHoldShareMin">The least share of the stock the hold of the enemy is filled to.</param>
public sealed record TrainingInputs(
    IReadOnlyDictionary<long, TrainingDesignDto> Designs,
    ShipCatalogDto Catalog,
    IReadOnlyList<string> BehaviorCodes,
    IReadOnlyList<string> TargetRuleCodes,
    IReadOnlyList<TrainingTemplate> Templates,
    string CycleConditionCode,
    string ApplyFormationActionCode,
    int ShipMax,
    int SquadronMax,
    int EnemyFormationMax,
    double EnemyHoldShareMin);

/// <summary>
/// What a training session is made of: the fleets of the two sides and the rules of the scenario of the enemy.
/// </summary>
/// <param name="Snapshot">The fleets of the two sides.</param>
/// <param name="EnemyRules">The rules the enemy fights by.</param>
public sealed record TrainingBuild(TrainingSnapshot Snapshot, IReadOnlyList<TrainingRuleRow> EnemyRules);

/// <summary>
/// Makes the two fleets of a training battle from the setup of the player (task 00074). The player's fleet is exactly what he asked for;
/// the enemy gets its squadrons, behaviors, targets, places, stock and scenario by chance from the seed, so the same seed makes the same enemy.
/// Everything here is a pure function of its arguments.
/// </summary>
public static class TrainingBuilder
{
    private const float DefaultPlace = 0.5f;
    private const double WholeStock = 1d;
    private const double ShareTolerance = 1e-6;

    /// <summary>
    /// Refuses a setup that cannot be fought: a project that is not the player's, no ships or too many, a hold or a squadron that is not valid.
    /// </summary>
    /// <param name="setup">The setup.</param>
    /// <param name="inputs">The references.</param>
    /// <exception cref="GameException">The setup is refused with its own code.</exception>
    public static void Validate(TrainingSetup setup, TrainingInputs inputs)
    {
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(inputs);

        CheckShips(setup.Player.Ships, inputs);

        if (!setup.Enemy.Mirror)
        {
            CheckShips(setup.Enemy.Ships ?? [], inputs);
        }

        CheckHold(setup.Player, inputs);
        CheckSquadrons(setup.Player, inputs);
    }

    /// <summary>
    /// Builds the fleets of the two sides.
    /// </summary>
    /// <param name="sessionId">The session: its identifier makes the identifiers of everything built.</param>
    /// <param name="playerId">The player.</param>
    /// <param name="setup">The setup, already validated.</param>
    /// <param name="seed">The seed of the chance.</param>
    /// <param name="inputs">The references.</param>
    /// <returns>The fleets and the rules of the enemy.</returns>
    public static TrainingBuild Build(long sessionId, string playerId, TrainingSetup setup, long seed, TrainingInputs inputs)
    {
        ArgumentException.ThrowIfNullOrEmpty(playerId);
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(inputs);

        Random chance = new(unchecked((int)seed ^ (int)(seed >> 32)));
        int formationIndex = 0;

        (IReadOnlyList<BattleShipDto> playerShips, Dictionary<long, Queue<long>> playerPool) = Ships(sessionId, 0, setup.Player.Ships, inputs);
        IReadOnlyList<TrainingShipLine> enemyLines = setup.Enemy.Mirror ? setup.Player.Ships : setup.Enemy.Ships ?? [];
        (IReadOnlyList<BattleShipDto> enemyShips, _) = Ships(sessionId, playerShips.Count, enemyLines, inputs);

        long playerFleetId = TrainingIds.FleetId(sessionId, TrainingIds.PlayerFleetSlot);
        long enemyFleetId = TrainingIds.FleetId(sessionId, TrainingIds.EnemyFleetSlot);

        // The formation of the player is what he set up.
        IReadOnlyList<TrainingSquadronSetup> squadronSetups = setup.Player.Squadrons is { Count: > 0 } given
            ? given
            : [new TrainingSquadronSetup(null, inputs.BehaviorCodes[0], inputs.TargetRuleCodes[0], DefaultPlace, DefaultPlace, setup.Player.Ships, null)];
        List<BattleSquadronDto> playerSquadrons = [];

        foreach (TrainingSquadronSetup squadron in squadronSetups)
        {
            List<long> shipIds = [];

            foreach (TrainingShipLine line in squadron.Ships)
            {
                for (int i = 0; i < line.Count; i++)
                {
                    shipIds.Add(playerPool[line.DesignId].Dequeue());
                }
            }

            playerSquadrons.Add(new BattleSquadronDto(
                TrainingIds.FormationId(sessionId, ++formationIndex),
                squadron.Name ?? string.Empty,
                squadron.BehaviorCode,
                squadron.TargetRuleCode,
                squadron.DeployX,
                squadron.DeployY,
                shipIds,
                [.. squadron.HoldShares ?? []]));
        }

        BattleFormationDto playerFormation = new(TrainingIds.FormationId(sessionId, ++formationIndex), string.Empty, true, 1, playerSquadrons);

        // The enemy gets one formation or several by chance, each with squadrons, behaviors, targets and places by chance.
        int formationCount = chance.Next(1, Math.Max(1, inputs.EnemyFormationMax) + 1);
        List<BattleFormationDto> enemyFormations = [];

        for (int i = 0; i < formationCount; i++)
        {
            enemyFormations.Add(EnemyFormation(sessionId, ++formationIndex, i == 0, enemyShips, inputs, chance));
            formationIndex += enemyFormations[i].Squadrons.Count;
        }

        BattleHoldDto playerHold = Hold(playerFleetId, playerShips, setup.Player.Hold ?? [], inputs);
        BattleHoldDto enemyHold = EnemyHold(enemyFleetId, enemyShips, setup.Player.Hold ?? [], inputs, chance);
        List<TrainingRuleRow> enemyRules = EnemyRules(enemyFormations, inputs, chance);
        TrainingSnapshot snapshot = new(
            [
                new TrainingFleetData(new BattleFleetDto(playerFleetId, playerId, string.Empty, [.. playerShips.Select(ship => ship.ShipId)]), playerShips, [playerFormation], playerHold),
                new TrainingFleetData(new BattleFleetDto(enemyFleetId, TrainingIds.EnemyPlayerId(sessionId), string.Empty, [.. enemyShips.Select(ship => ship.ShipId)]), enemyShips, enemyFormations, enemyHold),
            ],
            [
                .. playerShips.Concat(enemyShips)
                    .Select(ship => ship.DesignId)
                    .Distinct()
                    .Order()
                    .Select(designId => new TrainingDesignInfo(designId, inputs.Designs[designId].Name, inputs.Designs[designId].ClassNameKey)),
            ]);

        return new TrainingBuild(snapshot, enemyRules);
    }

    private static void CheckShips(IReadOnlyList<TrainingShipLine> lines, TrainingInputs inputs)
    {
        if (lines.Count == 0 || lines.Sum(line => line.Count) == 0)
        {
            throw new GameException(CombatErrorCodes.TrainingEmpty, "A side of a training battle has no ships.");
        }

        if (lines.Any(line => line.Count <= 0) || lines.Select(line => line.DesignId).Distinct().Count() != lines.Count)
        {
            throw new GameException(CombatErrorCodes.TrainingEmpty, "The ships of a side name a project twice or have no number.");
        }

        if (lines.Any(line => !inputs.Designs.ContainsKey(line.DesignId)))
        {
            throw new GameException(CombatErrorCodes.TrainingDesignUnknown, "A ship of a training battle is not a project of the player.");
        }

        if (lines.Sum(line => (long)line.Count) > inputs.ShipMax)
        {
            throw new GameException(CombatErrorCodes.TrainingShipLimit, "A side of a training battle has more ships than the settings allow.");
        }
    }

    private static void CheckHold(TrainingPlayerSetup player, TrainingInputs inputs)
    {
        IReadOnlyList<TrainingHoldLine> hold = player.Hold ?? [];

        if (hold.Select(line => (line.Kind, line.PartTypeId)).Distinct().Count() != hold.Count || hold.Any(line => line.Quantity <= 0 || line.Quantity > int.MaxValue))
        {
            throw new GameException(CombatErrorCodes.TrainingHoldInvalid, "The hold names a stock twice or has no number.");
        }

        HashSet<int> usable = [.. UsableAmmunition(player.Ships, inputs)];
        Dictionary<int, ShipHullDto> drones = inputs.Catalog.Hulls.Where(hull => hull.Drone is not null).ToDictionary(hull => hull.Id);
        double droneMass = 0d;

        foreach (TrainingHoldLine line in hold)
        {
            if (line.Kind == TrainingHoldKinds.Ammo && usable.Contains(line.PartTypeId))
            {
                continue;
            }

            if (line.Kind == TrainingHoldKinds.Drone && drones.TryGetValue(line.PartTypeId, out ShipHullDto? hull))
            {
                droneMass += line.Quantity * (double)hull.Weight;

                continue;
            }

            throw new GameException(CombatErrorCodes.TrainingHoldInvalid, "The hold names a round no weapon of the ships takes, or a drone that does not exist.");
        }

        double capacity = player.Ships.Sum(line => (double)inputs.Designs[line.DesignId].HoldCapacity * line.Count);

        if (droneMass > capacity)
        {
            throw new GameException(CombatErrorCodes.TrainingHoldInvalid, "The drones weigh more than the holds take.");
        }
    }

    private static void CheckSquadrons(TrainingPlayerSetup player, TrainingInputs inputs)
    {
        if (player.Squadrons is not { Count: > 0 } squadrons)
        {
            return;
        }

        bool bad = squadrons.Count > inputs.SquadronMax
            || squadrons.Any(squadron =>
                squadron.Ships.Count == 0
                || squadron.Ships.Any(line => line.Count <= 0)
                || !inputs.BehaviorCodes.Contains(squadron.BehaviorCode)
                || !inputs.TargetRuleCodes.Contains(squadron.TargetRuleCode)
                || !float.IsFinite(squadron.DeployX)
                || !float.IsFinite(squadron.DeployY)
                || squadron.DeployX is < 0f or > 1f
                || squadron.DeployY is < 0f or > 1f
                || (squadron.HoldShares ?? []).Any(share => share.Share is < 0f or > 1f));

        // The shares of the common hold name a stock the hold has, and the shares of one stock add up to at most the whole.
        HashSet<(string Kind, int PartTypeId)> stocks = [.. (player.Hold ?? []).Select(line => (line.Kind, line.PartTypeId))];
        List<BattleHoldShareDto> shares = [.. squadrons.SelectMany(squadron => squadron.HoldShares ?? [])];

        if (shares.Any(share => !stocks.Contains((share.Kind, share.PartTypeId)))
            || shares.GroupBy(share => (share.Kind, share.PartTypeId)).Any(group => group.Sum(share => (double)share.Share) > WholeStock + ShareTolerance))
        {
            throw new GameException(CombatErrorCodes.TrainingHoldInvalid, "The shares of a squadron name a stock the hold does not have, or one stock is shared out more than once.");
        }

        // Every ship of the side is in exactly one squadron.
        Dictionary<long, int> placed = squadrons
            .SelectMany(squadron => squadron.Ships)
            .GroupBy(line => line.DesignId)
            .ToDictionary(group => group.Key, group => group.Sum(line => line.Count));
        Dictionary<long, int> wanted = player.Ships.ToDictionary(line => line.DesignId, line => line.Count);

        if (bad || placed.Count != wanted.Count || wanted.Any(pair => placed.GetValueOrDefault(pair.Key) != pair.Value))
        {
            throw new GameException(CombatErrorCodes.TrainingSquadronInvalid, "The squadrons do not hold every ship of the side exactly once.");
        }
    }

    /// <summary>
    /// The rounds the weapons of a project take.
    /// </summary>
    /// <param name="design">The project.</param>
    /// <param name="catalog">The catalog of the ships.</param>
    /// <returns>The rounds, in the order of their identifiers.</returns>
    public static IReadOnlyList<int> AmmunitionOf(TrainingDesignDto design, ShipCatalogDto catalog)
    {
        ArgumentNullException.ThrowIfNull(design);
        ArgumentNullException.ThrowIfNull(catalog);

        HashSet<int> partTypes = [.. design.Modules.Select(module => module.PartTypeId)];

        return
        [
            .. catalog.Modules
                .Where(module => partTypes.Contains(module.Id) && module.AmmunitionIds is { Count: > 0 })
                .SelectMany(module => module.AmmunitionIds!)
                .Distinct()
                .Order(),
        ];
    }

    /// <summary>
    /// The weapons of a project that take rounds, each with how many one ship carries, the size of its magazine and the rounds it takes.
    /// </summary>
    /// <param name="design">The project.</param>
    /// <param name="catalog">The catalog of the ships.</param>
    /// <returns>The weapons, in the order of their identifiers.</returns>
    public static IReadOnlyList<Api.TrainingWeaponDto> WeaponsOf(TrainingDesignDto design, ShipCatalogDto catalog)
    {
        ArgumentNullException.ThrowIfNull(design);
        ArgumentNullException.ThrowIfNull(catalog);

        Dictionary<int, ShipModuleDto> modules = catalog.Modules.ToDictionary(module => module.Id);

        return
        [
            .. design.Modules
                .Where(stack => !stack.IsHull && modules.TryGetValue(stack.PartTypeId, out ShipModuleDto? known) && known.AmmunitionIds is { Count: > 0 })
                .GroupBy(stack => stack.PartTypeId)
                .OrderBy(group => group.Key)
                .Select(group => new Api.TrainingWeaponDto(
                    group.Key,
                    modules[group.Key].NameKey,
                    group.Sum(stack => stack.Quantity),
                    (double)modules[group.Key].Magazine,
                    [.. modules[group.Key].AmmunitionIds!.Order()])),
        ];
    }

    /// <summary>
    /// The rounds the weapons of some ships take: the rounds of the catalog named by the weapons that stand in the projects.
    /// </summary>
    private static IEnumerable<int> UsableAmmunition(IReadOnlyList<TrainingShipLine> lines, TrainingInputs inputs)
    {
        HashSet<int> partTypes = [.. lines.SelectMany(line => inputs.Designs[line.DesignId].Modules.Select(module => module.PartTypeId))];

        return inputs.Catalog.Modules
            .Where(module => partTypes.Contains(module.Id) && module.AmmunitionIds is { Count: > 0 })
            .SelectMany(module => module.AmmunitionIds!)
            .Distinct()
            .Order();
    }

    private static (IReadOnlyList<BattleShipDto> Ships, Dictionary<long, Queue<long>> Pool) Ships(
        long sessionId,
        int offset,
        IReadOnlyList<TrainingShipLine> lines,
        TrainingInputs inputs)
    {
        List<BattleShipDto> ships = [];
        Dictionary<long, Queue<long>> pool = [];
        int index = offset;

        foreach (TrainingShipLine line in lines)
        {
            TrainingDesignDto design = inputs.Designs[line.DesignId];

            if (!pool.TryGetValue(line.DesignId, out Queue<long>? queue))
            {
                queue = new Queue<long>();
                pool[line.DesignId] = queue;
            }

            for (int i = 0; i < line.Count; i++)
            {
                index++;
                long shipId = TrainingIds.ShipId(sessionId, index);

                ships.Add(new BattleShipDto(
                    shipId,
                    design.DesignId,
                    0m,
                    [.. design.Modules.Select(module => module with { ModuleId = TrainingIds.ModuleId(index, module.ModuleId) })],
                    DesignName: design.Name));
                queue.Enqueue(shipId);
            }
        }

        return (ships, pool);
    }

    private static BattleHoldDto Hold(long fleetId, IReadOnlyList<BattleShipDto> ships, IReadOnlyList<TrainingHoldLine> lines, TrainingInputs inputs) =>
        new(
            fleetId,
            [.. ships.Select(ship => new BattleHoldShipDto(ship.ShipId, inputs.Designs[ship.DesignId].HoldCapacity, inputs.Designs[ship.DesignId].HoldCapacity))],
            [.. lines.OrderBy(line => line.PartTypeId).Select(line => new BattleHoldPartDto(line.PartTypeId, line.Quantity))]);

    /// <summary>
    /// The stock of the hold of the enemy: for every round its weapons take, a share of what its magazines can hold; for every drone the player
    /// took, a share of the player's number. The share is by chance, from the least share of the settings up to the whole.
    /// </summary>
    private static BattleHoldDto EnemyHold(
        long fleetId,
        IReadOnlyList<BattleShipDto> ships,
        IReadOnlyList<TrainingHoldLine> playerHold,
        TrainingInputs inputs,
        Random chance)
    {
        Dictionary<int, ShipModuleDto> modules = inputs.Catalog.Modules.ToDictionary(module => module.Id);
        Dictionary<int, double> need = [];

        foreach (BattleShipDto ship in ships)
        {
            foreach (BattleShipModuleDto stack in ship.Modules.Where(entry => !entry.IsHull))
            {
                if (!modules.TryGetValue(stack.PartTypeId, out ShipModuleDto? weapon) || weapon.AmmunitionIds is not { Count: > 0 })
                {
                    continue;
                }

                foreach (int roundId in weapon.AmmunitionIds)
                {
                    need[roundId] = need.GetValueOrDefault(roundId) + (stack.Quantity * (double)weapon.Magazine);
                }
            }
        }

        List<BattleHoldPartDto> parts = [];

        foreach ((int roundId, double wanted) in need.OrderBy(pair => pair.Key))
        {
            parts.Add(new BattleHoldPartDto(roundId, Math.Max(1L, (long)Math.Ceiling(wanted * Share(inputs, chance)))));
        }

        double capacity = ships.Sum(ship => (double)inputs.Designs[ship.DesignId].HoldCapacity);
        Dictionary<int, ShipHullDto> droneHulls = inputs.Catalog.Hulls.Where(hull => hull.Drone is not null).ToDictionary(hull => hull.Id);
        double droneMass = 0d;

        foreach (TrainingHoldLine line in playerHold.Where(entry => entry.Kind == TrainingHoldKinds.Drone).OrderBy(entry => entry.PartTypeId))
        {
            double weight = (double)droneHulls[line.PartTypeId].Weight;
            long quantity = Math.Max(1L, (long)Math.Ceiling(line.Quantity * Share(inputs, chance)));
            long room = weight <= 0d ? quantity : (long)Math.Floor((capacity - droneMass) / weight);
            long taken = Math.Min(quantity, Math.Max(0L, room));

            if (taken > 0)
            {
                parts.Add(new BattleHoldPartDto(line.PartTypeId, taken));
                droneMass += taken * weight;
            }
        }

        return new BattleHoldDto(
            fleetId,
            [.. ships.Select(ship => new BattleHoldShipDto(ship.ShipId, inputs.Designs[ship.DesignId].HoldCapacity, inputs.Designs[ship.DesignId].HoldCapacity))],
            [.. parts.OrderBy(part => part.PartTypeId)]);
    }

    private static double Share(TrainingInputs inputs, Random chance) =>
        inputs.EnemyHoldShareMin + ((1d - inputs.EnemyHoldShareMin) * chance.NextDouble());

    /// <summary>
    /// A formation of the enemy by chance: the ships are shuffled and dealt into a random number of squadrons, each with a behavior, a rule of the
    /// targets and a place of its own.
    /// </summary>
    private static BattleFormationDto EnemyFormation(
        long sessionId,
        int formationIndex,
        bool isDefault,
        IReadOnlyList<BattleShipDto> ships,
        TrainingInputs inputs,
        Random chance)
    {
        long[] order = [.. ships.Select(ship => ship.ShipId)];

        for (int i = order.Length - 1; i > 0; i--)
        {
            int j = chance.Next(i + 1);

            (order[i], order[j]) = (order[j], order[i]);
        }

        int squadronCount = chance.Next(1, Math.Max(1, Math.Min(order.Length, inputs.SquadronMax)) + 1);
        List<long>[] members = [.. Enumerable.Range(0, squadronCount).Select(_ => new List<long>())];

        for (int i = 0; i < order.Length; i++)
        {
            members[i % squadronCount].Add(order[i]);
        }

        List<BattleSquadronDto> squadrons = [];

        for (int i = 0; i < squadronCount; i++)
        {
            squadrons.Add(new BattleSquadronDto(
                TrainingIds.FormationId(sessionId, formationIndex + i + 1),
                string.Empty,
                inputs.BehaviorCodes[chance.Next(inputs.BehaviorCodes.Count)],
                inputs.TargetRuleCodes[chance.Next(inputs.TargetRuleCodes.Count)],
                chance.NextSingle(),
                chance.NextSingle(),
                members[i],
                []));
        }

        return new BattleFormationDto(TrainingIds.FormationId(sessionId, formationIndex), string.Empty, isDefault, 1, squadrons);
    }

    /// <summary>
    /// The scenario of the enemy: the rules of a template picked by chance and, when the enemy has several formations, the rule that applies one of
    /// them in the deployment.
    /// </summary>
    private static List<TrainingRuleRow> EnemyRules(IReadOnlyList<BattleFormationDto> formations, TrainingInputs inputs, Random chance)
    {
        List<TrainingRuleRow> rules = [];

        if (formations.Count > 1)
        {
            int pick = chance.Next(formations.Count);

            if (pick > 0)
            {
                rules.Add(new TrainingRuleRow(
                    0,
                    inputs.CycleConditionCode,
                    ScenarioOperators.GreaterOrEqual,
                    0d,
                    inputs.ApplyFormationActionCode,
                    JsonSerializer.Serialize(new ScenarioActionParams(FormationId: formations[pick].Id))));
            }
        }

        if (inputs.Templates.Count > 0)
        {
            rules.AddRange(inputs.Templates[chance.Next(inputs.Templates.Count)].Rules);
        }

        return [.. rules.Select((rule, index) => rule with { Position = index + 1 })];
    }
}
