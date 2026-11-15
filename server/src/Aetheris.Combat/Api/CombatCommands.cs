using System.Text.Json;
using System.Text.Json.Serialization;
using Aetheris.Combat.Engine;
using Aetheris.Combat.Services;
using Aetheris.Core.Commands;
using FluentValidation;

namespace Aetheris.Combat.Api;

/// <summary>
/// Gives the orders of the squadrons of the player for the cycle, and in the deployment the places (task 00065).
/// </summary>
public sealed class GiveCombatOrdersCommand : Command<GiveCombatOrdersCommand.Request, JsonElement>
{
    /// <summary>The route of the command.</summary>
    public const string RoutePath = "/api/v1/combat/orders";

    /// <summary>The code of the action.</summary>
    public const string Code = "combat.orders";

    private readonly CombatPlayService _play;

    /// <summary>
    /// Initializes a new instance of the <see cref="GiveCombatOrdersCommand"/> class.
    /// </summary>
    /// <param name="play">What the players do in a battle.</param>
    public GiveCombatOrdersCommand(CombatPlayService play)
    {
        ArgumentNullException.ThrowIfNull(play);

        _play = play;
    }

    /// <inheritdoc />
    public override string Route => RoutePath;

    /// <inheritdoc />
    public override string ActionCode => Code;

    /// <inheritdoc />
    public override void DefineRules(AbstractValidator<Request> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);

        rules.RuleFor(request => request.BattleId).NotNull().GreaterThan(0);
        rules.RuleFor(request => request.Orders).NotNull();
    }

    /// <inheritdoc />
    public override OwnedObjectReference? GetTarget(Request request) => null;

    /// <inheritdoc />
    public override async Task<JsonElement> ExecuteAsync(Request request, CommandContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        BattleViewDto view = await _play.OrdersAsync(context.PlayerId, request.BattleId!.Value, request.Orders!, cancellationToken).ConfigureAwait(false);

        return JsonSerializer.SerializeToElement(view, CombatJson.Options);
    }

    /// <summary>The body of the request.</summary>
    /// <param name="BattleId">The battle.</param>
    /// <param name="Orders">The orders of the squadrons.</param>
    public sealed record Request(
        [property: JsonPropertyName("battle_id")] long? BattleId,
        [property: JsonPropertyName("orders")] IReadOnlyList<CombatOrderDocument>? Orders);
}

/// <summary>
/// Says that the fleets of the player are ready, so the phase can end at once (task 00065).
/// </summary>
public sealed class ReadyCombatCommand : Command<ReadyCombatCommand.Request, JsonElement>
{
    /// <summary>The route of the command.</summary>
    public const string RoutePath = "/api/v1/combat/ready";

    /// <summary>The code of the action.</summary>
    public const string Code = "combat.ready";

    private readonly CombatPlayService _play;

    /// <summary>
    /// Initializes a new instance of the <see cref="ReadyCombatCommand"/> class.
    /// </summary>
    /// <param name="play">What the players do in a battle.</param>
    public ReadyCombatCommand(CombatPlayService play)
    {
        ArgumentNullException.ThrowIfNull(play);

        _play = play;
    }

    /// <inheritdoc />
    public override string Route => RoutePath;

    /// <inheritdoc />
    public override string ActionCode => Code;

    /// <inheritdoc />
    public override void DefineRules(AbstractValidator<Request> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);

        rules.RuleFor(request => request.BattleId).NotNull().GreaterThan(0);
        rules.RuleFor(request => request.Ready).NotNull();
    }

    /// <inheritdoc />
    public override OwnedObjectReference? GetTarget(Request request) => null;

    /// <inheritdoc />
    public override async Task<JsonElement> ExecuteAsync(Request request, CommandContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        BattleViewDto view = await _play.ReadyAsync(context.PlayerId, request.BattleId!.Value, request.Ready!.Value, cancellationToken).ConfigureAwait(false);

        return JsonSerializer.SerializeToElement(view, CombatJson.Options);
    }

    /// <summary>The body of the request.</summary>
    /// <param name="BattleId">The battle.</param>
    /// <param name="Ready">Whether the player is ready.</param>
    public sealed record Request(
        [property: JsonPropertyName("battle_id")] long? BattleId,
        [property: JsonPropertyName("ready")] bool? Ready);
}

/// <summary>
/// Switches a fleet to another of its battle formations, in the deployment (task 00065).
/// </summary>
public sealed class SwitchCombatFormationCommand : Command<SwitchCombatFormationCommand.Request, JsonElement>
{
    /// <summary>The route of the command.</summary>
    public const string RoutePath = "/api/v1/combat/formation";

    /// <summary>The code of the action.</summary>
    public const string Code = "combat.formation";

    private readonly CombatPlayService _play;

    /// <summary>
    /// Initializes a new instance of the <see cref="SwitchCombatFormationCommand"/> class.
    /// </summary>
    /// <param name="play">What the players do in a battle.</param>
    public SwitchCombatFormationCommand(CombatPlayService play)
    {
        ArgumentNullException.ThrowIfNull(play);

        _play = play;
    }

    /// <inheritdoc />
    public override string Route => RoutePath;

    /// <inheritdoc />
    public override string ActionCode => Code;

    /// <inheritdoc />
    public override void DefineRules(AbstractValidator<Request> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);

        rules.RuleFor(request => request.BattleId).NotNull().GreaterThan(0);
        rules.RuleFor(request => request.FleetId).NotNull().GreaterThan(0);
        rules.RuleFor(request => request.FormationId).NotNull().GreaterThan(0);
    }

    /// <inheritdoc />
    public override OwnedObjectReference? GetTarget(Request request) => null;

    /// <inheritdoc />
    public override async Task<JsonElement> ExecuteAsync(Request request, CommandContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        BattleViewDto view = await _play
            .SwitchFormationAsync(context.PlayerId, request.BattleId!.Value, request.FleetId!.Value, request.FormationId!.Value, cancellationToken)
            .ConfigureAwait(false);

        return JsonSerializer.SerializeToElement(view, CombatJson.Options);
    }

    /// <summary>The body of the request.</summary>
    /// <param name="BattleId">The battle.</param>
    /// <param name="FleetId">The fleet.</param>
    /// <param name="FormationId">The formation.</param>
    public sealed record Request(
        [property: JsonPropertyName("battle_id")] long? BattleId,
        [property: JsonPropertyName("fleet_id")] long? FleetId,
        [property: JsonPropertyName("formation_id")] long? FormationId);
}

/// <summary>
/// Splits the rounds of a fleet over its ships by hand, in the deployment (task 00065).
/// </summary>
public sealed class SplitCombatHoldCommand : Command<SplitCombatHoldCommand.Request, JsonElement>
{
    /// <summary>The route of the command.</summary>
    public const string RoutePath = "/api/v1/combat/hold";

    /// <summary>The code of the action.</summary>
    public const string Code = "combat.hold";

    private readonly CombatPlayService _play;

    /// <summary>
    /// Initializes a new instance of the <see cref="SplitCombatHoldCommand"/> class.
    /// </summary>
    /// <param name="play">What the players do in a battle.</param>
    public SplitCombatHoldCommand(CombatPlayService play)
    {
        ArgumentNullException.ThrowIfNull(play);

        _play = play;
    }

    /// <inheritdoc />
    public override string Route => RoutePath;

    /// <inheritdoc />
    public override string ActionCode => Code;

    /// <inheritdoc />
    public override void DefineRules(AbstractValidator<Request> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);

        rules.RuleFor(request => request.BattleId).NotNull().GreaterThan(0);
        rules.RuleFor(request => request.FleetId).NotNull().GreaterThan(0);
        rules.RuleFor(request => request.Ships).NotNull();
    }

    /// <inheritdoc />
    public override OwnedObjectReference? GetTarget(Request request) => null;

    /// <inheritdoc />
    public override async Task<JsonElement> ExecuteAsync(Request request, CommandContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        Dictionary<long, IReadOnlyList<CombatHoldItem>> ships = [];

        foreach (ShipRounds ship in request.Ships!)
        {
            ships[ship.ShipId] =
            [
                .. (ship.Ammo ?? []).Select(entry => new CombatHoldItem(HoldKinds.Ammo, entry.PartTypeId, entry.Quantity)),
                .. (ship.Drones ?? []).Select(entry => new CombatHoldItem(HoldKinds.Drone, entry.PartTypeId, entry.Quantity)),
            ];
        }

        BattleViewDto view = await _play
            .SplitHoldAsync(context.PlayerId, request.BattleId!.Value, request.FleetId!.Value, ships, cancellationToken)
            .ConfigureAwait(false);

        return JsonSerializer.SerializeToElement(view, CombatJson.Options);
    }

    /// <summary>The rounds of one part a ship gets.</summary>
    /// <param name="PartTypeId">The part.</param>
    /// <param name="Quantity">How many.</param>
    public sealed record Rounds(
        [property: JsonPropertyName("part_type_id")] int PartTypeId,
        [property: JsonPropertyName("quantity")] long Quantity);

    /// <summary>What one ship gets.</summary>
    /// <param name="ShipId">The ship.</param>
    /// <param name="Ammo">The rounds, by part; when the field is absent the rounds stay as they are.</param>
    /// <param name="Drones">The drones, by part; when the field is absent the drones stay as they are.</param>
    public sealed record ShipRounds(
        [property: JsonPropertyName("ship_id")] long ShipId,
        [property: JsonPropertyName("ammo")] IReadOnlyList<Rounds>? Ammo,
        [property: JsonPropertyName("drones")] IReadOnlyList<Rounds>? Drones);

    /// <summary>The body of the request.</summary>
    /// <param name="BattleId">The battle.</param>
    /// <param name="FleetId">The fleet.</param>
    /// <param name="Ships">What every ship gets.</param>
    public sealed record Request(
        [property: JsonPropertyName("battle_id")] long? BattleId,
        [property: JsonPropertyName("fleet_id")] long? FleetId,
        [property: JsonPropertyName("ships")] IReadOnlyList<ShipRounds>? Ships);
}

/// <summary>
/// Splits a squadron or merges two squadrons of the player (task 00065).
/// </summary>
public sealed class ChangeCombatSquadronsCommand : Command<ChangeCombatSquadronsCommand.Request, JsonElement>
{
    /// <summary>The route of the command.</summary>
    public const string RoutePath = "/api/v1/combat/squadrons";

    /// <summary>The code of the action.</summary>
    public const string Code = "combat.squadrons";

    private readonly CombatPlayService _play;

    /// <summary>
    /// Initializes a new instance of the <see cref="ChangeCombatSquadronsCommand"/> class.
    /// </summary>
    /// <param name="play">What the players do in a battle.</param>
    public ChangeCombatSquadronsCommand(CombatPlayService play)
    {
        ArgumentNullException.ThrowIfNull(play);

        _play = play;
    }

    /// <inheritdoc />
    public override string Route => RoutePath;

    /// <inheritdoc />
    public override string ActionCode => Code;

    /// <inheritdoc />
    public override void DefineRules(AbstractValidator<Request> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);

        rules.RuleFor(request => request.BattleId).NotNull().GreaterThan(0);
        rules.RuleFor(request => request.Action).NotNull().NotEmpty();
        rules.RuleFor(request => request.SquadronId).NotNull().GreaterThan(0);
    }

    /// <inheritdoc />
    public override OwnedObjectReference? GetTarget(Request request) => null;

    /// <inheritdoc />
    public override async Task<JsonElement> ExecuteAsync(Request request, CommandContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        BattleViewDto view = await _play
            .SquadronsAsync(
                context.PlayerId,
                request.BattleId!.Value,
                request.Action!,
                request.SquadronId!.Value,
                request.ShipIds,
                request.TargetSquadronId,
                cancellationToken)
            .ConfigureAwait(false);

        return JsonSerializer.SerializeToElement(view, CombatJson.Options);
    }

    /// <summary>The body of the request.</summary>
    /// <param name="BattleId">The battle.</param>
    /// <param name="Action">The action: <c>split</c> or <c>merge</c>.</param>
    /// <param name="SquadronId">The squadron.</param>
    /// <param name="ShipIds">For a split: the ships that leave.</param>
    /// <param name="TargetSquadronId">For a merge: the squadron that takes the ships.</param>
    public sealed record Request(
        [property: JsonPropertyName("battle_id")] long? BattleId,
        [property: JsonPropertyName("action")] string? Action,
        [property: JsonPropertyName("squadron_id")] long? SquadronId,
        [property: JsonPropertyName("ship_ids")] IReadOnlyList<long>? ShipIds,
        [property: JsonPropertyName("target_squadron_id")] long? TargetSquadronId);
}

/// <summary>
/// Saves the squadrons of a fleet as they stand in the battle as one of its battle formations (task 00065).
/// </summary>
public sealed class SaveCombatFormationCommand : Command<SaveCombatFormationCommand.Request, JsonElement>
{
    /// <summary>The route of the command.</summary>
    public const string RoutePath = "/api/v1/combat/formation/save";

    /// <summary>The code of the action.</summary>
    public const string Code = "combat.formation_save";

    private readonly CombatPlayService _play;

    /// <summary>
    /// Initializes a new instance of the <see cref="SaveCombatFormationCommand"/> class.
    /// </summary>
    /// <param name="play">What the players do in a battle.</param>
    public SaveCombatFormationCommand(CombatPlayService play)
    {
        ArgumentNullException.ThrowIfNull(play);

        _play = play;
    }

    /// <inheritdoc />
    public override string Route => RoutePath;

    /// <inheritdoc />
    public override string ActionCode => Code;

    /// <inheritdoc />
    public override void DefineRules(AbstractValidator<Request> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);

        rules.RuleFor(request => request.BattleId).NotNull().GreaterThan(0);
        rules.RuleFor(request => request.FleetId).NotNull().GreaterThan(0);
        rules.RuleFor(request => request.FormationId).NotNull().GreaterThan(0);
    }

    /// <inheritdoc />
    public override OwnedObjectReference? GetTarget(Request request) => null;

    /// <inheritdoc />
    public override async Task<JsonElement> ExecuteAsync(Request request, CommandContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        BattleViewDto view = await _play
            .SaveFormationAsync(context.PlayerId, request.BattleId!.Value, request.FleetId!.Value, request.FormationId!.Value, cancellationToken)
            .ConfigureAwait(false);

        return JsonSerializer.SerializeToElement(view, CombatJson.Options);
    }

    /// <summary>The body of the request.</summary>
    /// <param name="BattleId">The battle.</param>
    /// <param name="FleetId">The fleet.</param>
    /// <param name="FormationId">The formation that is overwritten.</param>
    public sealed record Request(
        [property: JsonPropertyName("battle_id")] long? BattleId,
        [property: JsonPropertyName("fleet_id")] long? FleetId,
        [property: JsonPropertyName("formation_id")] long? FormationId);
}

/// <summary>
/// Saves the rules of the scenario of a fleet (task 00067).
/// </summary>
public sealed class SaveCombatScenarioCommand : Command<SaveCombatScenarioCommand.Request, JsonElement>
{
    /// <summary>The route of the command.</summary>
    public const string RoutePath = "/api/v1/combat/scenarios/save";

    /// <summary>The action code of the command.</summary>
    public const string Code = "combat.scenario_save";

    private readonly ScenarioService _scenarios;

    /// <summary>
    /// Initializes a new instance of the <see cref="SaveCombatScenarioCommand"/> class.
    /// </summary>
    /// <param name="scenarios">The scenarios of the fleets.</param>
    public SaveCombatScenarioCommand(ScenarioService scenarios)
    {
        ArgumentNullException.ThrowIfNull(scenarios);

        _scenarios = scenarios;
    }

    /// <inheritdoc />
    public override string Route => RoutePath;

    /// <inheritdoc />
    public override string ActionCode => Code;

    /// <inheritdoc />
    public override void DefineRules(AbstractValidator<Request> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);

        rules.RuleFor(request => request.FleetId).NotNull().GreaterThan(0);
        rules.RuleFor(request => request.ExpectedVersion).NotNull();
        rules.RuleFor(request => request.Rules).NotNull();
    }

    /// <inheritdoc />
    public override OwnedObjectReference? GetTarget(Request request) => null;

    /// <inheritdoc />
    public override async Task<JsonElement> ExecuteAsync(Request request, CommandContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        ScenarioDto scenario = await _scenarios
            .SaveAsync(context.PlayerId, request.FleetId!.Value, request.Rules!, request.ExpectedVersion!.Value, cancellationToken)
            .ConfigureAwait(false);

        return JsonSerializer.SerializeToElement(scenario, CombatJson.Options);
    }

    /// <summary>
    /// The request: the fleet, the version the player read and the rules.
    /// </summary>
    /// <param name="FleetId">The fleet.</param>
    /// <param name="ExpectedVersion">The version the player read.</param>
    /// <param name="Rules">The rules, in order.</param>
    public sealed record Request(
        [property: JsonPropertyName("fleet_id")] long? FleetId,
        [property: JsonPropertyName("expected_version")] int? ExpectedVersion,
        [property: JsonPropertyName("rules")] IReadOnlyList<ScenarioRuleDto>? Rules);
}

/// <summary>
/// Copies the rules of a template into the scenario of a fleet (task 00067).
/// </summary>
public sealed class ApplyCombatScenarioTemplateCommand : Command<ApplyCombatScenarioTemplateCommand.Request, JsonElement>
{
    /// <summary>The route of the command.</summary>
    public const string RoutePath = "/api/v1/combat/scenarios/template";

    /// <summary>The action code of the command.</summary>
    public const string Code = "combat.scenario_template";

    private readonly ScenarioService _scenarios;

    /// <summary>
    /// Initializes a new instance of the <see cref="ApplyCombatScenarioTemplateCommand"/> class.
    /// </summary>
    /// <param name="scenarios">The scenarios of the fleets.</param>
    public ApplyCombatScenarioTemplateCommand(ScenarioService scenarios)
    {
        ArgumentNullException.ThrowIfNull(scenarios);

        _scenarios = scenarios;
    }

    /// <inheritdoc />
    public override string Route => RoutePath;

    /// <inheritdoc />
    public override string ActionCode => Code;

    /// <inheritdoc />
    public override void DefineRules(AbstractValidator<Request> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);

        rules.RuleFor(request => request.FleetId).NotNull().GreaterThan(0);
        rules.RuleFor(request => request.TemplateCode).NotEmpty();
    }

    /// <inheritdoc />
    public override OwnedObjectReference? GetTarget(Request request) => null;

    /// <inheritdoc />
    public override async Task<JsonElement> ExecuteAsync(Request request, CommandContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        ScenarioDto scenario = await _scenarios
            .ApplyTemplateAsync(context.PlayerId, request.FleetId!.Value, request.TemplateCode!, cancellationToken)
            .ConfigureAwait(false);

        return JsonSerializer.SerializeToElement(scenario, CombatJson.Options);
    }

    /// <summary>
    /// The request: the fleet and the template.
    /// </summary>
    /// <param name="FleetId">The fleet.</param>
    /// <param name="TemplateCode">The neutral code of the template.</param>
    public sealed record Request(
        [property: JsonPropertyName("fleet_id")] long? FleetId,
        [property: JsonPropertyName("template_code")] string? TemplateCode);
}

/// <summary>
/// Runs the scenario of a fleet against a test opponent in the simulator (task 00067). It writes nothing to the tables of the battles.
/// </summary>
public sealed class CheckCombatScenarioCommand : Command<CheckCombatScenarioCommand.Request, JsonElement>
{
    /// <summary>The route of the command.</summary>
    public const string RoutePath = "/api/v1/combat/scenarios/check";

    /// <summary>The action code of the command.</summary>
    public const string Code = "combat.scenario_check";

    private readonly ScenarioCheckService _checks;

    /// <summary>
    /// Initializes a new instance of the <see cref="CheckCombatScenarioCommand"/> class.
    /// </summary>
    /// <param name="checks">The check of the scenarios.</param>
    public CheckCombatScenarioCommand(ScenarioCheckService checks)
    {
        ArgumentNullException.ThrowIfNull(checks);

        _checks = checks;
    }

    /// <inheritdoc />
    public override string Route => RoutePath;

    /// <inheritdoc />
    public override string ActionCode => Code;

    /// <inheritdoc />
    public override void DefineRules(AbstractValidator<Request> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);

        rules.RuleFor(request => request.FleetId).NotNull().GreaterThan(0);
        rules.RuleFor(request => request.Opponent).NotEmpty();
    }

    /// <inheritdoc />
    public override OwnedObjectReference? GetTarget(Request request) => null;

    /// <inheritdoc />
    public override async Task<JsonElement> ExecuteAsync(Request request, CommandContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        ScenarioCheckDto outcome = await _checks
            .CheckAsync(context.PlayerId, request.FleetId!.Value, request.Opponent!, cancellationToken)
            .ConfigureAwait(false);

        return JsonSerializer.SerializeToElement(outcome, CombatJson.Options);
    }

    /// <summary>
    /// The request: the fleet and the test opponent.
    /// </summary>
    /// <param name="FleetId">The fleet.</param>
    /// <param name="Opponent">One of <see cref="ScenarioOpponents"/>.</param>
    public sealed record Request(
        [property: JsonPropertyName("fleet_id")] long? FleetId,
        [property: JsonPropertyName("opponent")] string? Opponent);
}


/// <summary>
/// Starts a training battle from the setup of the player (task 00074).
/// </summary>
public sealed class StartTrainingCommand : Command<StartTrainingCommand.Request, JsonElement>
{
    /// <summary>The route of the command.</summary>
    public const string RoutePath = "/api/v1/combat/training/start";

    /// <summary>The code of the action.</summary>
    public const string Code = "combat.training_start";

    private readonly TrainingService _training;

    /// <summary>
    /// Initializes a new instance of the <see cref="StartTrainingCommand"/> class.
    /// </summary>
    /// <param name="training">The training battles.</param>
    public StartTrainingCommand(TrainingService training)
    {
        ArgumentNullException.ThrowIfNull(training);

        _training = training;
    }

    /// <inheritdoc />
    public override string Route => RoutePath;

    /// <inheritdoc />
    public override string ActionCode => Code;

    /// <inheritdoc />
    public override void DefineRules(AbstractValidator<Request> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);

        rules.RuleFor(request => request.Player).NotNull();
        rules.RuleFor(request => request.Enemy).NotNull();
    }

    /// <inheritdoc />
    public override OwnedObjectReference? GetTarget(Request request) => null;

    /// <inheritdoc />
    public override async Task<JsonElement> ExecuteAsync(Request request, CommandContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        long battleId = await _training
            .StartAsync(context.PlayerId, new TrainingSetup(request.Player!, request.Enemy!), cancellationToken)
            .ConfigureAwait(false);

        return JsonSerializer.SerializeToElement(new TrainingStartedDto(battleId), CombatJson.Options);
    }

    /// <summary>
    /// The request: the setup of the two sides.
    /// </summary>
    /// <param name="Player">The side of the player.</param>
    /// <param name="Enemy">The enemy.</param>
    public sealed record Request(
        [property: JsonPropertyName("player")] TrainingPlayerSetup? Player,
        [property: JsonPropertyName("enemy")] TrainingEnemySetup? Enemy);
}

/// <summary>
/// Starts the same training battle again with the same enemy (task 00074).
/// </summary>
public sealed class RepeatTrainingCommand : Command<RepeatTrainingCommand.Request, JsonElement>
{
    /// <summary>The route of the command.</summary>
    public const string RoutePath = "/api/v1/combat/training/repeat";

    /// <summary>The code of the action.</summary>
    public const string Code = "combat.training_repeat";

    private readonly TrainingService _training;

    /// <summary>
    /// Initializes a new instance of the <see cref="RepeatTrainingCommand"/> class.
    /// </summary>
    /// <param name="training">The training battles.</param>
    public RepeatTrainingCommand(TrainingService training)
    {
        ArgumentNullException.ThrowIfNull(training);

        _training = training;
    }

    /// <inheritdoc />
    public override string Route => RoutePath;

    /// <inheritdoc />
    public override string ActionCode => Code;

    /// <inheritdoc />
    public override void DefineRules(AbstractValidator<Request> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);

        rules.RuleFor(request => request.BattleId).NotNull().GreaterThan(0);
    }

    /// <inheritdoc />
    public override OwnedObjectReference? GetTarget(Request request) => null;

    /// <inheritdoc />
    public override async Task<JsonElement> ExecuteAsync(Request request, CommandContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        long battleId = await _training.RepeatAsync(context.PlayerId, request.BattleId!.Value, cancellationToken).ConfigureAwait(false);

        return JsonSerializer.SerializeToElement(new TrainingStartedDto(battleId), CombatJson.Options);
    }

    /// <summary>
    /// The request: the battle to repeat.
    /// </summary>
    /// <param name="BattleId">The training battle.</param>
    public sealed record Request([property: JsonPropertyName("battle_id")] long? BattleId);
}

/// <summary>
/// Ends a training battle at once and removes everything of it (task 00074).
/// </summary>
public sealed class AbortTrainingCommand : Command<AbortTrainingCommand.Request, JsonElement>
{
    /// <summary>The route of the command.</summary>
    public const string RoutePath = "/api/v1/combat/training/abort";

    /// <summary>The code of the action.</summary>
    public const string Code = "combat.training_abort";

    private readonly TrainingService _training;

    /// <summary>
    /// Initializes a new instance of the <see cref="AbortTrainingCommand"/> class.
    /// </summary>
    /// <param name="training">The training battles.</param>
    public AbortTrainingCommand(TrainingService training)
    {
        ArgumentNullException.ThrowIfNull(training);

        _training = training;
    }

    /// <inheritdoc />
    public override string Route => RoutePath;

    /// <inheritdoc />
    public override string ActionCode => Code;

    /// <inheritdoc />
    public override void DefineRules(AbstractValidator<Request> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);

        rules.RuleFor(request => request.BattleId).NotNull().GreaterThan(0);
    }

    /// <inheritdoc />
    public override OwnedObjectReference? GetTarget(Request request) => null;

    /// <inheritdoc />
    public override async Task<JsonElement> ExecuteAsync(Request request, CommandContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        await _training.AbortAsync(context.PlayerId, request.BattleId!.Value, cancellationToken).ConfigureAwait(false);

        return JsonSerializer.SerializeToElement(new { battle_id = request.BattleId }, CombatJson.Options);
    }

    /// <summary>
    /// The request: the battle to end.
    /// </summary>
    /// <param name="BattleId">The training battle.</param>
    public sealed record Request([property: JsonPropertyName("battle_id")] long? BattleId);
}
