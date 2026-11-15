using System.Security.Claims;
using Aetheris.Combat.Api;
using Aetheris.Core.Errors;
using Aetheris.Core.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Aetheris.Combat.Services;

/// <summary>
/// The reads of the battles of a player (task 00065): the list of the active battles, a battle as the
/// own side sees it, and a counted segment. The writes are commands with a key of idempotency.
/// </summary>
public static class CombatEndpoints
{
    /// <summary>The prefix of the routes of the battles.</summary>
    public const string Prefix = "/api/v1/combat";

    /// <summary>
    /// Maps the reads of the battles.
    /// </summary>
    /// <param name="endpoints">The endpoint builder.</param>
    /// <returns>The same builder.</returns>
    public static IEndpointRouteBuilder Map(IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        RouteGroupBuilder combat = endpoints.MapGroup(Prefix)
            .RequireAuthorization(SecurityPolicies.Player)
            .RequireRateLimiting(RateLimitGroups.Command);

        combat.MapGet("/active", async (
            ClaimsPrincipal user,
            CombatPlayService play,
            CancellationToken cancellationToken) =>
            Results.Json(await play.ListActiveAsync(PlayerId(user), cancellationToken).ConfigureAwait(false), CombatJson.Options));

        combat.MapGet("/{battleId:long}", async (
            long battleId,
            ClaimsPrincipal user,
            CombatPlayService play,
            CancellationToken cancellationToken) =>
            Results.Json(await play.GetAsync(PlayerId(user), battleId, cancellationToken).ConfigureAwait(false), CombatJson.Options));

        combat.MapGet("/{battleId:long}/segments/{cycle:int}", async (
            long battleId,
            int cycle,
            ClaimsPrincipal user,
            CombatPlayService play,
            CancellationToken cancellationToken) =>
            Results.Json(await play.SegmentAsync(PlayerId(user), battleId, cycle, cancellationToken).ConfigureAwait(false), CombatJson.Options));

        combat.MapGet("/training", async (
            ClaimsPrincipal user,
            TrainingService training,
            CancellationToken cancellationToken) =>
            Results.Json(await training.GetAsync(PlayerId(user), cancellationToken).ConfigureAwait(false), CombatJson.Options));

        combat.MapGet("/references", async (
            CombatReferenceReadService references,
            CancellationToken cancellationToken) =>
            Results.Json(await references.ReadAsync(cancellationToken).ConfigureAwait(false), CombatJson.Options));

        combat.MapGet("/scenarios/{fleetId:long}", async (
            long fleetId,
            ClaimsPrincipal user,
            ScenarioService scenarios,
            CancellationToken cancellationToken) =>
            Results.Json(await scenarios.GetAsync(PlayerId(user), fleetId, cancellationToken).ConfigureAwait(false), CombatJson.Options));

        return endpoints;
    }

    private static string PlayerId(ClaimsPrincipal user) =>
        user.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new GameException(GameErrorCodes.NotAuthenticated, "The request has no player.");
}
