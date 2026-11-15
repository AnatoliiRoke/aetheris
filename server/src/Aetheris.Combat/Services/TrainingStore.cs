using System.Text.Json;
using Aetheris.Combat.Data;
using Aetheris.Combat.Data.Entities;
using Aetheris.Fleet.Api;
using Microsoft.EntityFrameworkCore;

namespace Aetheris.Combat.Services;

/// <summary>
/// Reads and writes what a training session made from its setup (task 00074): the fleets, their ships, formations and holds. A session is
/// read once for the request that asks for it and the document is kept for the rest of the request.
/// </summary>
public sealed class TrainingStore
{
    private readonly CombatDbContext _dbContext;
    private readonly Dictionary<long, TrainingSnapshot?> _snapshots = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="TrainingStore"/> class.
    /// </summary>
    /// <param name="dbContext">The combat context.</param>
    public TrainingStore(CombatDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);

        _dbContext = dbContext;
    }

    /// <summary>
    /// Reads what a session made.
    /// </summary>
    /// <param name="sessionId">The session.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The snapshot, or <see langword="null"/> when the session is gone.</returns>
    public async Task<TrainingSnapshot?> SnapshotAsync(long sessionId, CancellationToken cancellationToken)
    {
        if (_snapshots.TryGetValue(sessionId, out TrainingSnapshot? known))
        {
            return known;
        }

        string? json = await _dbContext.TrainingSessions.AsNoTracking()
            .Where(entry => entry.Id == sessionId)
            .Select(entry => entry.SnapshotJson)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        TrainingSnapshot? snapshot = json is null ? null : JsonSerializer.Deserialize<TrainingSnapshot>(json, TrainingJson.Options);

        _snapshots[sessionId] = snapshot;

        return snapshot;
    }

    /// <summary>
    /// Reads a fleet of a session.
    /// </summary>
    /// <param name="fleetId">The fleet, a negative identifier.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The fleet, or <see langword="null"/> when it does not exist.</returns>
    public async Task<TrainingFleetData?> FleetAsync(long fleetId, CancellationToken cancellationToken)
    {
        TrainingSnapshot? snapshot = await SnapshotAsync(TrainingIds.SessionOfFleet(fleetId), cancellationToken).ConfigureAwait(false);

        return snapshot?.Fleets.FirstOrDefault(fleet => fleet.Fleet.FleetId == fleetId);
    }

    /// <summary>
    /// Writes a formation of a fleet of a session: the same fields a real fleet keeps, in the document of the session.
    /// </summary>
    /// <param name="fleetId">The fleet.</param>
    /// <param name="formationId">The formation.</param>
    /// <param name="input">What to write.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A task that completes when the formation is written.</returns>
    public async Task SaveFormationAsync(long fleetId, long formationId, SaveBattleFormationInput input, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);

        long sessionId = TrainingIds.SessionOfFleet(fleetId);
        CombatTrainingSessionEntity? session = await _dbContext.TrainingSessions
            .SingleOrDefaultAsync(entry => entry.Id == sessionId, cancellationToken)
            .ConfigureAwait(false);

        if (session is null)
        {
            return;
        }

        TrainingSnapshot snapshot = JsonSerializer.Deserialize<TrainingSnapshot>(session.SnapshotJson, TrainingJson.Options)!;
        TrainingFleetData fleet = snapshot.Fleets.First(entry => entry.Fleet.FleetId == fleetId);
        BattleFormationDto? formation = fleet.Formations.FirstOrDefault(entry => entry.Id == formationId);

        if (formation is null)
        {
            return;
        }

        long nextSquadron = fleet.Formations
            .SelectMany(entry => entry.Squadrons.Select(squadron => squadron.Id).Append(entry.Id))
            .Select(id => -id - (sessionId * TrainingIds.FormationStride))
            .DefaultIfEmpty(0)
            .Max();
        List<BattleSquadronDto> squadrons = [];

        foreach (BattleSquadronInput squadron in input.Squadrons ?? [])
        {
            nextSquadron++;
            squadrons.Add(new BattleSquadronDto(
                TrainingIds.FormationId(sessionId, checked((int)nextSquadron)),
                squadron.Name ?? string.Empty,
                squadron.BehaviorCode ?? string.Empty,
                squadron.TargetRuleCode ?? string.Empty,
                squadron.DeployX,
                squadron.DeployY,
                [.. squadron.ShipIds ?? []],
                [.. squadron.HoldShares ?? []]));
        }

        BattleFormationDto written = formation with { Name = input.Name ?? formation.Name, Version = formation.Version + 1, Squadrons = squadrons };
        TrainingFleetData changed = fleet with { Formations = [.. fleet.Formations.Select(entry => entry.Id == formationId ? written : entry)] };
        TrainingSnapshot next = snapshot with { Fleets = [.. snapshot.Fleets.Select(entry => entry.Fleet.FleetId == fleetId ? changed : entry)] };

        session.SnapshotJson = JsonSerializer.Serialize(next, TrainingJson.Options);
        _snapshots[sessionId] = next;
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
