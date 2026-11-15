using System.Text.Json;
using System.Text.Json.Serialization;
using Aetheris.Core.Commands;
using Aetheris.Fleet.Services;
using FluentValidation;

namespace Aetheris.Fleet.Api;

/// <summary>
/// Writes the whole content of a battle formation (task 00071).
/// </summary>
public sealed class SaveBattleFormationCommand : Command<SaveBattleFormationCommand.Request, JsonElement>
{
    /// <summary>The route of the command.</summary>
    public const string RoutePath = "/api/v1/fleet/battle-formations/save";

    /// <summary>The code of the action.</summary>
    public const string Code = "fleet.battle_formation_save";

    private readonly BattleFormationService _formations;

    /// <summary>
    /// Initializes a new instance of the <see cref="SaveBattleFormationCommand"/> class.
    /// </summary>
    /// <param name="formations">The battle formations.</param>
    public SaveBattleFormationCommand(BattleFormationService formations)
    {
        ArgumentNullException.ThrowIfNull(formations);

        _formations = formations;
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
        rules.RuleFor(request => request.FormationId).NotNull().GreaterThan(0);
        rules.RuleFor(request => request.ExpectedVersion).NotNull();
        rules.RuleFor(request => request.Name).NotNull();
        rules.RuleFor(request => request.Squadrons).NotNull();
    }

    /// <inheritdoc />
    public override OwnedObjectReference? GetTarget(Request request) => null;

    /// <inheritdoc />
    public override async Task<JsonElement> ExecuteAsync(Request request, CommandContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        BattleFormationsViewDto view = await _formations
            .SaveAsync(
                context.PlayerId,
                request.FleetId!.Value,
                request.FormationId!.Value,
                new SaveBattleFormationInput(request.Name, request.Squadrons),
                request.ExpectedVersion!.Value,
                cancellationToken)
            .ConfigureAwait(false);

        return JsonSerializer.SerializeToElement(view, FleetJson.Options);
    }

    /// <summary>The body of the request.</summary>
    /// <param name="FleetId">The fleet.</param>
    /// <param name="FormationId">The formation.</param>
    /// <param name="ExpectedVersion">The version the player read.</param>
    /// <param name="Name">The name of the formation.</param>
    /// <param name="Squadrons">The squadrons.</param>
    public sealed record Request(
        [property: JsonPropertyName("fleet_id")] long? FleetId,
        [property: JsonPropertyName("formation_id")] long? FormationId,
        [property: JsonPropertyName("expected_version")] int? ExpectedVersion,
        [property: JsonPropertyName("name")] string? Name,
        [property: JsonPropertyName("squadrons")] IReadOnlyList<BattleSquadronInput>? Squadrons);
}

/// <summary>
/// Makes a battle formation, empty or as a copy of one formation of the same fleet (task 00071).
/// </summary>
public sealed class CreateBattleFormationCommand : Command<CreateBattleFormationCommand.Request, JsonElement>
{
    /// <summary>The route of the command.</summary>
    public const string RoutePath = "/api/v1/fleet/battle-formations/create";

    /// <summary>The code of the action.</summary>
    public const string Code = "fleet.battle_formation_create";

    private readonly BattleFormationService _formations;

    /// <summary>
    /// Initializes a new instance of the <see cref="CreateBattleFormationCommand"/> class.
    /// </summary>
    /// <param name="formations">The battle formations.</param>
    public CreateBattleFormationCommand(BattleFormationService formations)
    {
        ArgumentNullException.ThrowIfNull(formations);

        _formations = formations;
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
        rules.RuleFor(request => request.Name).NotNull();
    }

    /// <inheritdoc />
    public override OwnedObjectReference? GetTarget(Request request) => null;

    /// <inheritdoc />
    public override async Task<JsonElement> ExecuteAsync(Request request, CommandContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        BattleFormationsViewDto view = await _formations
            .CreateAsync(context.PlayerId, request.FleetId!.Value, request.Name, request.CopyFromFormationId, cancellationToken)
            .ConfigureAwait(false);

        return JsonSerializer.SerializeToElement(view, FleetJson.Options);
    }

    /// <summary>The body of the request.</summary>
    /// <param name="FleetId">The fleet.</param>
    /// <param name="Name">The name of the new formation.</param>
    /// <param name="CopyFromFormationId">The formation of the same fleet to copy, or nothing.</param>
    public sealed record Request(
        [property: JsonPropertyName("fleet_id")] long? FleetId,
        [property: JsonPropertyName("name")] string? Name,
        [property: JsonPropertyName("copy_from_formation_id")] long? CopyFromFormationId);
}

/// <summary>
/// Copies a battle formation of another fleet of the player into a fleet (task 00071).
/// </summary>
public sealed class CopyBattleFormationCommand : Command<CopyBattleFormationCommand.Request, JsonElement>
{
    /// <summary>The route of the command.</summary>
    public const string RoutePath = "/api/v1/fleet/battle-formations/copy-from";

    /// <summary>The code of the action.</summary>
    public const string Code = "fleet.battle_formation_copy";

    private readonly BattleFormationService _formations;

    /// <summary>
    /// Initializes a new instance of the <see cref="CopyBattleFormationCommand"/> class.
    /// </summary>
    /// <param name="formations">The battle formations.</param>
    public CopyBattleFormationCommand(BattleFormationService formations)
    {
        ArgumentNullException.ThrowIfNull(formations);

        _formations = formations;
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
        rules.RuleFor(request => request.SourceFleetId).NotNull().GreaterThan(0);
        rules.RuleFor(request => request.SourceFormationId).NotNull().GreaterThan(0);
        rules.RuleFor(request => request.Name).NotNull();
    }

    /// <inheritdoc />
    public override OwnedObjectReference? GetTarget(Request request) => null;

    /// <inheritdoc />
    public override async Task<JsonElement> ExecuteAsync(Request request, CommandContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        BattleFormationsViewDto view = await _formations
            .CopyFromAsync(
                context.PlayerId,
                request.FleetId!.Value,
                request.SourceFleetId!.Value,
                request.SourceFormationId!.Value,
                request.Name,
                cancellationToken)
            .ConfigureAwait(false);

        return JsonSerializer.SerializeToElement(view, FleetJson.Options);
    }

    /// <summary>The body of the request.</summary>
    /// <param name="FleetId">The fleet that receives the formation.</param>
    /// <param name="SourceFleetId">The fleet the formation is taken from.</param>
    /// <param name="SourceFormationId">The formation to copy.</param>
    /// <param name="Name">The name of the new formation.</param>
    public sealed record Request(
        [property: JsonPropertyName("fleet_id")] long? FleetId,
        [property: JsonPropertyName("source_fleet_id")] long? SourceFleetId,
        [property: JsonPropertyName("source_formation_id")] long? SourceFormationId,
        [property: JsonPropertyName("name")] string? Name);
}

/// <summary>
/// Deletes a battle formation that is not the default one (task 00071).
/// </summary>
public sealed class DeleteBattleFormationCommand : Command<DeleteBattleFormationCommand.Request, JsonElement>
{
    /// <summary>The route of the command.</summary>
    public const string RoutePath = "/api/v1/fleet/battle-formations/delete";

    /// <summary>The code of the action.</summary>
    public const string Code = "fleet.battle_formation_delete";

    private readonly BattleFormationService _formations;

    /// <summary>
    /// Initializes a new instance of the <see cref="DeleteBattleFormationCommand"/> class.
    /// </summary>
    /// <param name="formations">The battle formations.</param>
    public DeleteBattleFormationCommand(BattleFormationService formations)
    {
        ArgumentNullException.ThrowIfNull(formations);

        _formations = formations;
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
        rules.RuleFor(request => request.FormationId).NotNull().GreaterThan(0);
    }

    /// <inheritdoc />
    public override OwnedObjectReference? GetTarget(Request request) => null;

    /// <inheritdoc />
    public override async Task<JsonElement> ExecuteAsync(Request request, CommandContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        BattleFormationsViewDto view = await _formations
            .DeleteAsync(context.PlayerId, request.FleetId!.Value, request.FormationId!.Value, cancellationToken)
            .ConfigureAwait(false);

        return JsonSerializer.SerializeToElement(view, FleetJson.Options);
    }

    /// <summary>The body of the request.</summary>
    /// <param name="FleetId">The fleet.</param>
    /// <param name="FormationId">The formation.</param>
    public sealed record Request(
        [property: JsonPropertyName("fleet_id")] long? FleetId,
        [property: JsonPropertyName("formation_id")] long? FormationId);
}

/// <summary>
/// Makes a battle formation the default one of its fleet (task 00071).
/// </summary>
public sealed class SetDefaultBattleFormationCommand : Command<SetDefaultBattleFormationCommand.Request, JsonElement>
{
    /// <summary>The route of the command.</summary>
    public const string RoutePath = "/api/v1/fleet/battle-formations/default";

    /// <summary>The code of the action.</summary>
    public const string Code = "fleet.battle_formation_default";

    private readonly BattleFormationService _formations;

    /// <summary>
    /// Initializes a new instance of the <see cref="SetDefaultBattleFormationCommand"/> class.
    /// </summary>
    /// <param name="formations">The battle formations.</param>
    public SetDefaultBattleFormationCommand(BattleFormationService formations)
    {
        ArgumentNullException.ThrowIfNull(formations);

        _formations = formations;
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
        rules.RuleFor(request => request.FormationId).NotNull().GreaterThan(0);
    }

    /// <inheritdoc />
    public override OwnedObjectReference? GetTarget(Request request) => null;

    /// <inheritdoc />
    public override async Task<JsonElement> ExecuteAsync(Request request, CommandContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        BattleFormationsViewDto view = await _formations
            .SetDefaultAsync(context.PlayerId, request.FleetId!.Value, request.FormationId!.Value, cancellationToken)
            .ConfigureAwait(false);

        return JsonSerializer.SerializeToElement(view, FleetJson.Options);
    }

    /// <summary>The body of the request.</summary>
    /// <param name="FleetId">The fleet.</param>
    /// <param name="FormationId">The formation.</param>
    public sealed record Request(
        [property: JsonPropertyName("fleet_id")] long? FleetId,
        [property: JsonPropertyName("formation_id")] long? FormationId);
}
