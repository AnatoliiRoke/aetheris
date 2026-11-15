using Aetheris.Combat.Api;
using Aetheris.Combat.Data.Entities;
using Aetheris.Combat.Engine;
using Aetheris.Core.Errors;
using Aetheris.Core.Time;
using Aetheris.Fleet;
using Aetheris.Fleet.Api;
using Aetheris.Production;
using Aetheris.Production.Api;
using CombatSettings = Aetheris.Combat.Configuration.CombatSettings;
using EngineSettings = Aetheris.Combat.Engine.CombatSettings;

namespace Aetheris.Combat.Services;

/// <summary>
/// The test opponents a scenario can be checked against (task 00067). They are logical codes of the code.
/// </summary>
public static class ScenarioOpponents
{
    /// <summary>The opponent is a copy of the fleet.</summary>
    public const string Mirror = "mirror";

    /// <summary>The opponent is a copy of a share of the fleet, below one.</summary>
    public const string Weaker = "weaker";

    /// <summary>The opponent is a copy of the fleet and some more, above one.</summary>
    public const string Stronger = "stronger";

    /// <summary>Gets every opponent.</summary>
    public static IReadOnlyList<string> All { get; } = [Mirror, Weaker, Stronger];
}

/// <summary>
/// Runs the scenario of a fleet against a test opponent in the simulator and tells how it went (task 00067).
/// </summary>
/// <remarks>
/// <para>
/// The battle is counted in the memory of the request from the default formation of the fleet and the same rules a real battle
/// uses: at the start of every cycle the rules of the scenario look at the state and the first one that holds gives its orders,
/// then the engine counts the segment. The opponent is made of copies of the ships of the fleet and fights by the behavior of
/// its squadrons. Nothing is written to the tables of the battles; only the moment of the check is written, for the limit of
/// the rate.
/// </para>
/// <para>
/// A rule that applies a formation has no meaning here, because the check always starts from the default formation.
/// </para>
/// </remarks>
public sealed class ScenarioCheckService
{
    private const int MySide = 1;
    private const int OpponentSide = 2;
    private const double Hundred = 100d;

    private readonly IFleetModule _fleets;
    private readonly IProductionModule _production;
    private readonly BattleSetupService _setup;
    private readonly ScenarioService _scenarios;
    private readonly IGameClock _clock;

    /// <summary>
    /// Initializes a new instance of the <see cref="ScenarioCheckService"/> class.
    /// </summary>
    /// <param name="fleets">The fleet contract.</param>
    /// <param name="production">The production catalog.</param>
    /// <param name="setup">The setup of the battles.</param>
    /// <param name="scenarios">The scenarios of the fleets.</param>
    /// <param name="clock">The game clock.</param>
    public ScenarioCheckService(
        IFleetModule fleets,
        IProductionModule production,
        BattleSetupService setup,
        ScenarioService scenarios,
        IGameClock clock)
    {
        ArgumentNullException.ThrowIfNull(fleets);
        ArgumentNullException.ThrowIfNull(production);
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(scenarios);
        ArgumentNullException.ThrowIfNull(clock);

        _fleets = fleets;
        _production = production;
        _setup = setup;
        _scenarios = scenarios;
        _clock = clock;
    }

    /// <summary>
    /// Checks the scenario of a fleet.
    /// </summary>
    /// <param name="playerId">The player.</param>
    /// <param name="fleetId">The fleet.</param>
    /// <param name="opponent">One of <see cref="ScenarioOpponents"/>.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>How the fleet fared.</returns>
    public async Task<ScenarioCheckDto> CheckAsync(string playerId, long fleetId, string opponent, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(playerId);
        ArgumentException.ThrowIfNullOrEmpty(opponent);

        if (!ScenarioOpponents.All.Contains(opponent))
        {
            throw new GameException(CombatErrorCodes.ScenarioRuleInvalid, "The test opponent is unknown.");
        }

        await _scenarios.BeginCheckAsync(playerId, fleetId, cancellationToken).ConfigureAwait(false);

        CombatSettings settings = _setup.Settings();
        EngineSettings engine = settings.ToEngine();
        BattleBouts bout = await StartAsync(fleetId, opponent, settings, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ScenarioRule> rules = await _scenarios.ReadRulesForBattleAsync(fleetId, cancellationToken).ConfigureAwait(false);
        BattleLogic logic = await _setup.ReadLogicAsync(cancellationToken).ConfigureAwait(false);
        BattleState state = bout.State;
        BattleOutcome outcome = BattleOutcome.Draw;
        int cycles = 0;
        List<ScenarioFiredDto> fired = [];

        for (int cycle = 0; cycle < settings.MaxCycles; cycle++)
        {
            state = state with { Cycle = cycle };

            ScenarioContext context = ScenarioContextBuilder.Build(state, MySide, bout.FormationOfSquadron, engine);
            IReadOnlyList<ScenarioAction> actions = ScenarioRuleEngine.Evaluate(rules, context, ScenarioPhase.Orders, [.. bout.FormationOfSquadron.Values]);

            fired.AddRange(actions.Select(action => new ScenarioFiredDto(cycle, action.Position)));
            state = CombatCycleService.ApplyDocuments(state, ScenarioOrders.Documents(actions, state, bout.BattleOfFormation), logic);

            SegmentResult segment = SegmentSimulator.Run(state, new SegmentInput(settings.SegmentSeconds), engine);

            cycles++;
            state = CycleEnd.Apply(segment.NewState, engine) with { Cycle = cycle + 1 };

            if (segment.Outcome.Kind != OutcomeKinds.Continue)
            {
                outcome = segment.Outcome;

                break;
            }
        }

        List<ShipState> mine = [.. state.Ships.Where(ship => ship.SideId == MySide)];
        double lost = mine.Count == 0 ? 0 : (double)mine.Count(ship => ship.Destroyed) / mine.Count * Hundred;
        List<ShipState> others = [.. state.Ships.Where(ship => ship.SideId == OpponentSide)];
        double opponentLost = others.Count == 0 ? 0 : (double)others.Count(ship => ship.Destroyed) / others.Count * Hundred;
        string result = outcome.Kind == OutcomeKinds.SideWon
            ? outcome.SideId == MySide ? "victory" : "defeat"
            : "draw";

        return new ScenarioCheckDto(result, lost, cycles, opponentLost, fired);
    }

    /// <summary>
    /// Makes the state the check starts from: the ships of the fleet in their squadrons and in their places, and the ships of
    /// the opponent against them.
    /// </summary>
    private async Task<BattleBouts> StartAsync(long fleetId, string opponent, CombatSettings settings, CancellationToken cancellationToken)
    {
        IReadOnlyList<BattleFormationDto> formations = await _fleets.GetBattleFormationsAsync(fleetId, cancellationToken).ConfigureAwait(false);
        BattleFormationDto formation = formations.FirstOrDefault(entry => entry.IsDefault)
            ?? throw new GameException(CombatErrorCodes.ScenarioFleetEmpty, "The fleet has no formation.");

        if (formation.Squadrons.Sum(squadron => squadron.ShipIds.Count) == 0)
        {
            throw new GameException(CombatErrorCodes.ScenarioFleetEmpty, "The fleet has no ships.");
        }

        List<CombatSquadronEntity> rows =
        [
            .. formation.Squadrons.Select(squadron => new CombatSquadronEntity
            {
                Id = squadron.Id,
                SideId = MySide,
                Name = squadron.Name,
                BehaviorCode = squadron.BehaviorCode,
                TargetRuleCode = squadron.TargetRuleCode,
                DeployX = squadron.DeployX,
                DeployY = squadron.DeployY,
                FormationSquadronId = squadron.Id,
                ShipIds = [.. squadron.ShipIds],
            }),
        ];
        IReadOnlyList<ShipState> built = await _setup.BuildShipsAsync(rows, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ShipState> mine = await WithHoldsAsync(fleetId, built, cancellationToken).ConfigureAwait(false);
        (List<ShipState> others, List<CombatSquadronEntity> otherRows) = OpponentOf(mine, rows, opponent, settings);

        List<CombatSquadronEntity> all = [.. rows, .. otherRows];
        Dictionary<long, DeploymentZone> zones = new()
        {
            [MySide] = DeploymentZone.FromBearing(0d, settings),
            [OpponentSide] = DeploymentZone.FromBearing(Math.PI, settings),
        };
        IReadOnlyList<ShipState> placed = BattleSetupService.Place([.. mine, .. others], all, zones, new Dictionary<long, DeploymentZone>(), settings);
        BattleLogic logic = await _setup.ReadLogicAsync(cancellationToken).ConfigureAwait(false);
        BattleState start = new(
            0,
            0,
            unchecked((ulong)BattleSeed.Mix(fleetId, _clock.GameNow)),
            new FieldState(settings.FieldWidth, settings.FieldHeight, []),
            [new SideState(MySide, true), new SideState(OpponentSide, false)],
            [],
            placed,
            [],
            []);
        BattleState composed = BattleSetupService.Compose(start, all, logic);
        Dictionary<long, long> battleOfFormation = rows.ToDictionary(row => row.FormationSquadronId!.Value, row => row.Id);

        return new BattleBouts(composed, battleOfFormation, battleOfFormation.ToDictionary(pair => pair.Value, pair => pair.Key));
    }

    /// <summary>
    /// Gives the ships their rounds and drones from the common hold of the fleet, split in the memory of the request.
    /// </summary>
    private async Task<IReadOnlyList<ShipState>> WithHoldsAsync(long fleetId, IReadOnlyList<ShipState> ships, CancellationToken cancellationToken)
    {
        BattleHoldDto hold = await _fleets.GetBattleHoldAsync(fleetId, cancellationToken).ConfigureAwait(false);
        ShipCatalogDto catalog = await _production.GetShipCatalogAsync(cancellationToken).ConfigureAwait(false);
        (List<HoldStack> rounds, List<HoldStack> drones) = BattleSetupService.StocksOf(hold, catalog);
        Dictionary<long, long> capacity = hold.Ships.ToDictionary(entry => entry.ShipId, entry => entry.Capacity);
        List<ShipHoldSpec> specs = BattleSetupService.SpecsOf(ships, capacity);
        HashSet<long> carrierIds = [.. ships.Where(ship => ship.IsCarrier).Select(ship => ship.ShipId)];
        List<ShipHoldSpec> carriers = [.. specs.Where(spec => carrierIds.Contains(spec.ShipId))];
        HoldSplit roundSplit = rounds.Count == 0 ? new HoldSplit([]) : HoldSplitter.Split(new FleetHold(rounds), specs, null);
        HoldSplit droneSplit = carriers.Count == 0 || drones.Count == 0 ? new HoldSplit([]) : HoldSplitter.Split(new FleetHold(drones), carriers, null);
        List<HoldAssignment> given = [.. roundSplit.Shares.Concat(droneSplit.Shares).SelectMany(share => share.Assignments).Where(entry => entry.Count > 0)];

        return
        [
            .. ships.Select(ship => ship with
            {
                Ammo = given.Where(entry => entry.ShipId == ship.ShipId && entry.Kind == HoldKinds.Ammo).ToDictionary(entry => entry.PartTypeId, entry => entry.Count),
                HoldDrones = given.Where(entry => entry.ShipId == ship.ShipId && entry.Kind == HoldKinds.Drone).ToDictionary(entry => entry.PartTypeId, entry => entry.Count),
            }),
        ];
    }

    /// <summary>
    /// Makes the test opponent: copies of the ships of the fleet with negative identifiers, so they never meet a real ship, in
    /// squadrons that copy the squadrons of the fleet.
    /// </summary>
    private static (List<ShipState> Ships, List<CombatSquadronEntity> Rows) OpponentOf(
        IReadOnlyList<ShipState> mine,
        IReadOnlyList<CombatSquadronEntity> rows,
        string opponent,
        CombatSettings settings)
    {
        double share = opponent switch
        {
            ScenarioOpponents.Weaker => settings.ScenarioCheckWeakerShare,
            ScenarioOpponents.Stronger => settings.ScenarioCheckStrongerShare,
            _ => 1d,
        };
        List<ShipState> sources = [.. mine.OrderBy(ship => ship.ShipId)];
        int count = Math.Max(1, (int)Math.Ceiling(sources.Count * share));
        List<ShipState> ships = [];
        Dictionary<long, List<long>> members = [];

        for (int index = 0; index < count; index++)
        {
            ShipState source = sources[index % sources.Count];
            long id = -(index + 1);
            long squadronId = -source.SquadronId;

            ships.Add(source with { ShipId = id, SideId = OpponentSide, SquadronId = checked((int)squadronId) });

            if (!members.TryGetValue(squadronId, out List<long>? list))
            {
                list = [];
                members[squadronId] = list;
            }

            list.Add(id);
        }

        List<CombatSquadronEntity> otherRows =
        [
            .. members.Select(pair =>
            {
                CombatSquadronEntity model = rows.First(row => -row.Id == pair.Key);

                return new CombatSquadronEntity
                {
                    Id = pair.Key,
                    SideId = OpponentSide,
                    Name = model.Name,
                    BehaviorCode = model.BehaviorCode,
                    TargetRuleCode = model.TargetRuleCode,
                    DeployX = model.DeployX,
                    DeployY = model.DeployY,
                    ShipIds = [.. pair.Value],
                };
            }),
        ];

        return (ships, otherRows);
    }

    private sealed record BattleBouts(
        BattleState State,
        IReadOnlyDictionary<long, long> BattleOfFormation,
        IReadOnlyDictionary<long, long> FormationOfSquadron);
}
