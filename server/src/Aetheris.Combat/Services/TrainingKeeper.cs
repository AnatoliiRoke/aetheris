using System.Text.Json;
using Aetheris.Combat.Data;
using Aetheris.Combat.Data.Entities;
using Aetheris.Combat.Engine;
using Aetheris.Core.Time;
using Microsoft.EntityFrameworkCore;

namespace Aetheris.Combat.Services;

/// <summary>
/// Keeps the session of a training battle while the battle lives and writes its summary when it ends (task 00074). The battle itself is counted
/// by the cycles of every battle; this only knows what is special about a training one: nothing it does reaches the game, so the end of it
/// is a summary for the player and nothing else.
/// </summary>
public sealed class TrainingKeeper
{
    private const string ResultVictory = "victory";
    private const string ResultDefeat = "defeat";
    private const string ResultDraw = "draw";

    private readonly CombatDbContext _dbContext;
    private readonly IGameClock _clock;
    private readonly BattleSetupService _setup;

    /// <summary>
    /// Initializes a new instance of the <see cref="TrainingKeeper"/> class.
    /// </summary>
    /// <param name="dbContext">The combat context.</param>
    /// <param name="clock">The game clock.</param>
    /// <param name="setup">The builder of the state of a battle, which holds the settings.</param>
    public TrainingKeeper(CombatDbContext dbContext, IGameClock clock, BattleSetupService setup)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(setup);

        _dbContext = dbContext;
        _clock = clock;
        _setup = setup;
    }

    /// <summary>
    /// Tells whether a fleet is the enemy of a training battle: it is never there to answer, so its scenario acts for it in every phase.
    /// </summary>
    /// <param name="playerId">The player of the fleet in the battle.</param>
    /// <returns><see langword="true"/> for the player that is made for the enemy.</returns>
    public static bool IsEnemy(string playerId) =>
        playerId.StartsWith(TrainingIds.EnemyPlayerPrefix, StringComparison.Ordinal);

    /// <summary>
    /// Moves the end of an untouched session: a battle that goes on is kept as long as its phases come.
    /// </summary>
    /// <param name="battleId">The battle.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A task that completes when the session is changed.</returns>
    public async Task TouchAsync(long battleId, CancellationToken cancellationToken)
    {
        CombatTrainingSessionEntity? session = await _dbContext.TrainingSessions
            .SingleOrDefaultAsync(entry => entry.BattleId == battleId, cancellationToken)
            .ConfigureAwait(false);

        if (session is not null)
        {
            session.ExpiresAt = _clock.GameNow.AddSeconds(_setup.Settings().TrainingTtlSeconds);
        }
    }

    /// <summary>
    /// Ends a training battle: the summary is written into the session and nothing else changes anywhere.
    /// </summary>
    /// <param name="battle">The battle that is over, with its sides already told who won.</param>
    /// <param name="finalState">The state at the end.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A task that completes when the summary is written.</returns>
    public async Task FinishAsync(CombatBattleEntity battle, BattleState finalState, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(battle);
        ArgumentNullException.ThrowIfNull(finalState);

        CombatTrainingSessionEntity? session = await _dbContext.TrainingSessions
            .SingleOrDefaultAsync(entry => entry.BattleId == battle.Id, cancellationToken)
            .ConfigureAwait(false);

        if (session is null)
        {
            return;
        }

        TrainingSnapshot snapshot = JsonSerializer.Deserialize<TrainingSnapshot>(session.SnapshotJson, TrainingJson.Options)!;
        List<CombatFleetEntity> fleets = await _dbContext.CombatFleets.AsNoTracking()
            .Where(entry => entry.BattleId == battle.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        List<CombatSideEntity> sides = await _dbContext.Sides.AsNoTracking()
            .Where(entry => entry.BattleId == battle.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        CombatFleetEntity own = fleets.First(entry => entry.PlayerId == session.PlayerId);
        bool? winner = sides.Single(entry => entry.Id == own.SideId).Winner;
        TrainingSummary summary = new(
            winner switch
            {
                true => ResultVictory,
                false => ResultDefeat,
                null => ResultDraw,
            },
            battle.Cycle,
            _setup.Settings().MaxCycles,
            Lines(snapshot, finalState, checked((int)own.SideId), true),
            Lines(snapshot, finalState, checked((int)own.SideId), false));

        session.State = TrainingStates.Finished;
        session.SummaryJson = JsonSerializer.Serialize(summary, TrainingJson.Options);
        session.ExpiresAt = _clock.GameNow.AddSeconds(_setup.Settings().TrainingTtlSeconds);
    }

    /// <summary>
    /// Counts the ships of one side by project: how many there were, how many are destroyed, how many left alive and how many stayed damaged.
    /// </summary>
    private static List<TrainingSummaryLine> Lines(TrainingSnapshot snapshot, BattleState finalState, int playerSideId, bool ownSide)
    {
        Dictionary<long, long> designOfShip = snapshot.Fleets.SelectMany(fleet => fleet.Ships).ToDictionary(ship => ship.ShipId, ship => ship.DesignId);
        Dictionary<long, TrainingDesignInfo> designs = snapshot.Designs.ToDictionary(design => design.DesignId);

        return
        [
            .. finalState.Ships
                .Where(ship => (ship.SideId == playerSideId) == ownSide && designOfShip.ContainsKey(ship.ShipId))
                .GroupBy(ship => designOfShip[ship.ShipId])
                .OrderBy(group => group.Key)
                .Select(group => new TrainingSummaryLine(
                    group.Key,
                    designs[group.Key].Name,
                    designs[group.Key].ClassNameKey,
                    group.Count(),
                    group.Count(ship => ship.Destroyed),
                    group.Count(ship => !ship.Destroyed && ship.Left),
                    group.Count(ship => !ship.Destroyed && IsDamaged(ship)))),
        ];
    }

    private static bool IsDamaged(ShipState ship) =>
        ship.Hull < ship.HullMax || ship.Modules.Any(module => module.Integrity < module.IntegrityMax);
}
