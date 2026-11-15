using Aetheris.Combat.Data;
using Aetheris.Combat.Engine;
using Microsoft.EntityFrameworkCore;

namespace Aetheris.Combat.Services;

/// <summary>
/// Puts another battle formation on a fleet that is in a deployment (tasks 00065 and 00067): a player switches by hand and
/// a scenario switches for a player who is not there.
/// </summary>
public sealed class FormationSwitcher
{
    private readonly CombatDbContext _dbContext;
    private readonly BattleSetupService _setup;
    private readonly BattleStateStore _states;

    /// <summary>
    /// Initializes a new instance of the <see cref="FormationSwitcher"/> class.
    /// </summary>
    /// <param name="dbContext">The combat context.</param>
    /// <param name="setup">The builder of the state of a battle.</param>
    /// <param name="states">The kept states of the cycles.</param>
    public FormationSwitcher(CombatDbContext dbContext, BattleSetupService setup, BattleStateStore states)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(states);

        _dbContext = dbContext;
        _setup = setup;
        _states = states;
    }

    /// <summary>
    /// Switches a fleet to another of its formations: the orders the old squadrons had are dropped, the squadrons of the
    /// formation take their place, and a formation that names shares of the common hold brings its own split of it.
    /// </summary>
    /// <param name="battle">The battle.</param>
    /// <param name="fleet">The fleet in the battle.</param>
    /// <param name="formationId">The formation.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A task that completes when the squadrons and the holds are written.</returns>
    public async Task SwitchAsync(Data.Entities.CombatBattleEntity battle, Data.Entities.CombatFleetEntity fleet, long formationId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(battle);
        ArgumentNullException.ThrowIfNull(fleet);

        List<long> old = await _dbContext.Squadrons.AsNoTracking()
            .Where(entry => entry.BattleId == battle.Id && entry.FleetId == fleet.FleetId)
            .Select(entry => entry.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        await _dbContext.Orders.Where(entry => entry.BattleId == battle.Id && old.Contains(entry.SquadronId)).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);

        AppliedFormation applied = await _setup.ApplyFormationAsync(battle, fleet, formationId, cancellationToken).ConfigureAwait(false);

        // A formation that names shares of the common hold brings its own split of the rounds and the drones.
        if (applied.Plan.Any(entry => entry.HoldShares.Count > 0))
        {
            await ApplyHoldPlanAsync(battle, fleet.FleetId, applied, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Splits the hold of a fleet by the shares of the formation just applied and puts the result into the ships of the kept state.
    /// </summary>
    private async Task ApplyHoldPlanAsync(Data.Entities.CombatBattleEntity battle, long fleetId, AppliedFormation applied, CancellationToken cancellationToken)
    {
        BattleState state = await _states.ReadAsync(battle.Id, battle.Cycle, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException("The battle has no state for its cycle.");
        HashSet<long> members = [.. applied.Squadrons.SelectMany(entry => entry.ShipIds)];
        IReadOnlyList<ShipState> fleetShips = [.. state.Ships.Where(ship => members.Contains(ship.ShipId))];
        SplitHoldResult split = await _setup.SplitHoldAsync(battle, fleetId, fleetShips, applied.Plan, cancellationToken).ConfigureAwait(false);
        Dictionary<long, ShipState> changed = BattleSetupService.WithHolds(fleetShips, split.Holds).ToDictionary(ship => ship.ShipId);

        await _states.WriteAsync(
            battle.Id,
            battle.Cycle,
            state with { Ships = [.. state.Ships.Select(ship => changed.GetValueOrDefault(ship.ShipId, ship))] },
            cancellationToken).ConfigureAwait(false);
    }
}
