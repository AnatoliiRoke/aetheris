using System.Net;
using System.Text.Json;
using Aetheris.Combat;
using Aetheris.Combat.Api;
using Aetheris.Combat.Data;
using Aetheris.Combat.Data.Entities;
using Aetheris.Combat.Services;
using Aetheris.Tests.Infrastructure;
using Aetheris.Tests.Planets;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Aetheris.Tests.Fleet;

/// <summary>
/// The scenario of an offline side (task 00067): the default scenario of a fleet, its checks on save, and what it does for a side that is not there.
/// </summary>
public sealed partial class BattleStartTests
{
    private const string ScenarioRoute = "/api/v1/combat/scenarios";
    private const string ScenarioSaveRoute = "/api/v1/combat/scenarios/save";
    private const string ScenarioCheckRoute = "/api/v1/combat/scenarios/check";
    private const string ScenarioTemplateRoute = "/api/v1/combat/scenarios/template";
    private const string DefaultTemplateCode = "scenario_template_2";
    private const string AggressiveTemplateCode = "scenario_template_1";
    private const string CycleCondition = "scenario_condition_3";
    private const string RetreatFleetAction = "scenario_action_2";
    private const string NoSuchCode = "scenario_condition_9999";

    /// <summary>A fleet that never set a scenario starts with the rules of the default template, and the player may take another template.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task A_fleet_starts_with_the_default_template_and_can_take_another()
    {
        (_, Ship attacker, _) = await OpenBattleAsync(maxCycles: 3);

        JsonElement started = await ReadScenarioAsync(attacker.Owner, attacker.FleetId);

        Assert.Equal(DefaultTemplateCode, started.GetProperty("template_code").GetString());
        Assert.NotEmpty(started.GetProperty("rules").EnumerateArray());

        JsonElement changed = await CommandAsync(attacker.Owner, ScenarioTemplateRoute, new { fleet_id = attacker.FleetId, template_code = AggressiveTemplateCode });

        Assert.Equal(AggressiveTemplateCode, changed.GetProperty("template_code").GetString());
        Assert.True(changed.GetProperty("version").GetInt32() > started.GetProperty("version").GetInt32());

        using HttpResponseMessage unknown = await SendCommandAsync(attacker.Owner, ScenarioTemplateRoute, new { fleet_id = attacker.FleetId, template_code = "scenario_template_9999" });
        Assert.Equal(CombatErrorCodes.ScenarioTemplateUnknown, await TestAccounts.ReadErrorAsync(unknown));
    }

    /// <summary>A save of the scenario is refused for a foreign fleet, an unknown code and a stale version, and a good save raises the version.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task A_scenario_save_is_checked_and_versioned()
    {
        (_, Ship attacker, Ship defender) = await OpenBattleAsync(maxCycles: 3);
        JsonElement current = await ReadScenarioAsync(attacker.Owner, attacker.FleetId);
        int version = current.GetProperty("version").GetInt32();
        object good = ScenarioRule(1, CycleCondition, ">=", 0, RetreatFleetAction);

        using HttpResponseMessage foreign = await SendCommandAsync(attacker.Owner, ScenarioSaveRoute, new { fleet_id = defender.FleetId, expected_version = version, rules = new[] { good } });
        using HttpResponseMessage unknown = await SendCommandAsync(attacker.Owner, ScenarioSaveRoute, new { fleet_id = attacker.FleetId, expected_version = version, rules = new[] { ScenarioRule(1, NoSuchCode, ">=", 0, RetreatFleetAction) } });
        using HttpResponseMessage badOperator = await SendCommandAsync(attacker.Owner, ScenarioSaveRoute, new { fleet_id = attacker.FleetId, expected_version = version, rules = new[] { ScenarioRule(1, CycleCondition, "~", 0, RetreatFleetAction) } });
        using HttpResponseMessage stale = await SendCommandAsync(attacker.Owner, ScenarioSaveRoute, new { fleet_id = attacker.FleetId, expected_version = version + 5, rules = new[] { good } });

        Assert.Equal(Aetheris.Core.Errors.GameErrorCodes.NotYourObject, await TestAccounts.ReadErrorAsync(foreign));
        Assert.Equal(CombatErrorCodes.ScenarioRuleInvalid, await TestAccounts.ReadErrorAsync(unknown));
        Assert.Equal(CombatErrorCodes.ScenarioRuleInvalid, await TestAccounts.ReadErrorAsync(badOperator));
        Assert.Equal(CombatErrorCodes.ScenarioConflict, await TestAccounts.ReadErrorAsync(stale));

        JsonElement saved = await CommandAsync(attacker.Owner, ScenarioSaveRoute, new { fleet_id = attacker.FleetId, expected_version = version, rules = new[] { good } });

        Assert.Equal(version + 1, saved.GetProperty("version").GetInt32());
        Assert.Single(saved.GetProperty("rules").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, saved.GetProperty("template_code").ValueKind);
    }

    /// <summary>A scenario with more rules than the settings allow is refused.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task A_scenario_with_too_many_rules_is_refused()
    {
        (_, Ship attacker, _) = await OpenBattleAsync(maxCycles: 3);
        JsonElement current = await ReadScenarioAsync(attacker.Owner, attacker.FleetId);
        int limit = current.GetProperty("rule_max").GetInt32();
        object[] rules = [.. Enumerable.Range(1, limit + 1).Select(position => ScenarioRule(position, CycleCondition, ">=", 0, RetreatFleetAction))];

        using HttpResponseMessage response = await SendCommandAsync(attacker.Owner, ScenarioSaveRoute, new { fleet_id = attacker.FleetId, expected_version = current.GetProperty("version").GetInt32(), rules });

        Assert.Equal(CombatErrorCodes.ScenarioRuleLimit, await TestAccounts.ReadErrorAsync(response));
    }

    /// <summary>A side that is not there gets the orders of its scenario, and a side that gave its own orders is never overruled.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task The_scenario_acts_for_a_side_that_is_not_there_and_never_overrules_a_present_one()
    {
        (long battleId, Ship attacker, Ship defender) = await OpenBattleAsync(maxCycles: 3);

        // Both sides hold the same scenario: retreat at once. Only the one that is not there has it carried out.
        foreach (Ship ship in new[] { attacker, defender })
        {
            JsonElement current = await ReadScenarioAsync(ship.Owner, ship.FleetId);
            await CommandAsync(ship.Owner, ScenarioSaveRoute, new { fleet_id = ship.FleetId, expected_version = current.GetProperty("version").GetInt32(), rules = new[] { ScenarioRule(1, CycleCondition, ">=", 0, RetreatFleetAction) } });
        }

        await RunUntilAsync((await BattleAsync(battleId)).PhaseEndsAt);

        JsonElement view = await ReadBattleAsync(attacker.Owner, battleId);
        long attackerSquadron = view.GetProperty("my_squadrons")[0].GetProperty("id").GetInt64();
        JsonElement foreignView = await ReadBattleAsync(defender.Owner, battleId);
        long defenderSquadron = foreignView.GetProperty("my_squadrons")[0].GetProperty("id").GetInt64();
        CombatBattleEntity ordering = await BattleAsync(battleId);

        Assert.Equal(BattlePhases.Orders, ordering.Phase);

        await CommandAsync(attacker.Owner, OrdersRoute, new { battle_id = battleId, orders = new[] { Order(attackerSquadron, route: [new { x = 1000d, y = 1000d }], retreat: false) } });
        await RunUntilAsync(ordering.PhaseEndsAt);

        List<CombatOrderEntity> orders = await OrdersAsync(battleId, ordering.Cycle);
        CombatOrderEntity own = Assert.Single(orders, order => order.SquadronId == attackerSquadron);
        CombatOrderEntity carried = Assert.Single(orders, order => order.SquadronId == defenderSquadron);

        Assert.False(JsonDocument.Parse(own.OrderJson).RootElement.GetProperty("retreat").GetBoolean());
        Assert.True(JsonDocument.Parse(carried.OrderJson).RootElement.GetProperty("retreat").GetBoolean());
        Assert.Equal(defender.Owner.Account.UserId, carried.PlayerId);
    }

    /// <summary>A check of the scenario plays a run in memory: it writes no battle, no state and no segment, and a second check too soon is refused.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task A_scenario_check_writes_no_battle_and_is_limited_in_rate()
    {
        (long battleId, Ship attacker, _) = await OpenBattleAsync(maxCycles: 3);
        (int battles, int states, int segments) = await BattleRowCountsAsync();

        JsonElement outcome = await CommandAsync(attacker.Owner, ScenarioCheckRoute, new { fleet_id = attacker.FleetId, opponent = ScenarioOpponents.Mirror });

        Assert.False(string.IsNullOrEmpty(outcome.GetProperty("outcome").GetString()));
        Assert.True(outcome.GetProperty("cycles").GetInt32() > 0);
        Assert.InRange(outcome.GetProperty("opponent_losses_pct").GetDouble(), 0d, 100d);
        Assert.All(outcome.GetProperty("fired").EnumerateArray(), fired => Assert.True(fired.GetProperty("position").GetInt32() >= 1));

        // The scenario now says when the next check is allowed.
        JsonElement afterCheck = await ReadScenarioAsync(attacker.Owner, attacker.FleetId);

        Assert.NotEqual(JsonValueKind.Null, afterCheck.GetProperty("check_available_at").ValueKind);
        Assert.NotEqual(JsonValueKind.Null, afterCheck.GetProperty("updated_at").ValueKind);
        Assert.Equal((battles, states, segments), await BattleRowCountsAsync());
        Assert.Equal(1, await StateCountAsync(battleId));

        using HttpResponseMessage tooSoon = await SendCommandAsync(attacker.Owner, ScenarioCheckRoute, new { fleet_id = attacker.FleetId, opponent = ScenarioOpponents.Weaker });
        using HttpResponseMessage unknown = await SendCommandAsync(attacker.Owner, ScenarioCheckRoute, new { fleet_id = attacker.FleetId, opponent = "nobody" });

        Assert.Equal(CombatErrorCodes.ScenarioCheckTooSoon, await TestAccounts.ReadErrorAsync(tooSoon));
        Assert.Equal(CombatErrorCodes.ScenarioRuleInvalid, await TestAccounts.ReadErrorAsync(unknown));
    }

    private async Task<(int Battles, int States, int Segments)> BattleRowCountsAsync()
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        CombatDbContext context = scope.ServiceProvider.GetRequiredService<CombatDbContext>();

        return (await context.Battles.CountAsync(Token), await context.States.CountAsync(Token), await context.Segments.CountAsync(Token));
    }

    /// <summary>The references of the editor name the conditions with their units and bounds and the actions with the parameters they need.</summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task The_references_name_the_conditions_the_actions_and_the_templates_with_what_the_editor_needs()
    {
        (_, Ship attacker, _) = await OpenBattleAsync(maxCycles: 3);

        using HttpResponseMessage response = await attacker.Owner.Client.GetAsync($"{CombatRoute}/references", Token);
        string text = await response.Content.ReadAsStringAsync(Token);

        Assert.True(response.StatusCode == HttpStatusCode.OK, text);

        JsonElement root = JsonDocument.Parse(text).RootElement;
        JsonElement conditions = root.GetProperty("scenario_conditions");
        JsonElement actions = root.GetProperty("scenario_actions");

        Assert.Equal(6, conditions.GetArrayLength());
        Assert.Equal(7, actions.GetArrayLength());
        Assert.Equal(3, root.GetProperty("scenario_templates").GetArrayLength());
        Assert.Single(root.GetProperty("scenario_templates").EnumerateArray(), template => template.GetProperty("is_default").GetBoolean());
        Assert.NotEmpty(root.GetProperty("behaviors").EnumerateArray());
        Assert.NotEmpty(root.GetProperty("target_rules").EnumerateArray());

        JsonElement shield = Assert.Single(conditions.EnumerateArray(), condition => condition.GetProperty("about_squadron").GetBoolean());

        Assert.Equal("percent", shield.GetProperty("unit").GetString());
        Assert.Equal(0d, shield.GetProperty("min").GetDouble());
        Assert.Equal(100d, shield.GetProperty("max").GetDouble());

        JsonElement formation = Assert.Single(actions.EnumerateArray(), action => action.GetProperty("phase").GetString() == BattlePhases.Deploy);

        Assert.Equal(["formation"], formation.GetProperty("parameters").EnumerateArray().Select(parameter => parameter.GetString()));
        Assert.Contains(actions.EnumerateArray(), action => action.GetProperty("parameters").GetArrayLength() == 2);
        Assert.Contains(actions.EnumerateArray(), action => action.GetProperty("parameters").GetArrayLength() == 0);
    }

    private static object ScenarioRule(int position, string condition, string op, double value, string action) => new
    {
        position,
        condition_code = condition,
        @operator = op,
        value,
        action_code = action,
        action_params = new { },
    };

    private async Task<JsonElement> ReadScenarioAsync(PlanetsTestPlayer player, long fleetId)
    {
        using HttpResponseMessage response = await player.Client.GetAsync($"{ScenarioRoute}/{fleetId}", Token);
        string text = await response.Content.ReadAsStringAsync(Token);

        Assert.True(response.StatusCode == HttpStatusCode.OK, text);

        return JsonDocument.Parse(text).RootElement.Clone();
    }

    private async Task<List<CombatOrderEntity>> OrdersAsync(long battleId, int cycle)
    {
        using IServiceScope scope = _factory.Services.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<CombatDbContext>().Orders.AsNoTracking()
            .Where(entry => entry.BattleId == battleId && entry.Cycle == cycle)
            .ToListAsync(Token);
    }
}
