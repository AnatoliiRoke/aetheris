using System.Globalization;
using System.Text.Json;
using Aetheris.Core.Scheduling;
using Aetheris.Core.Time;
using Aetheris.Fleet.Abstractions;
using Aetheris.Fleet.Data;
using Aetheris.Fleet.Data.Entities;
using Aetheris.World.Api;
using Microsoft.EntityFrameworkCore;

namespace Aetheris.Fleet.Services;

/// <summary>
/// Opens a battle when a fleet with the intercept stance meets an enemy (task 00064).
/// </summary>
/// <remarks>
/// A fleet that stands still is checked once, by the fleets of its sector. A fleet that flies is
/// checked at the closest approach of the two uniform motions, by an event, not by a timer. The
/// fleet that holds the stance is the attacker. When both hold it, the lower fleet identifier is
/// the attacker. A peaceful meeting, with no attack and no stance, schedules nothing.
/// </remarks>
public sealed class InterceptService
{
    /// <summary>The event of a closest approach.</summary>
    public const string CheckEventType = "fleet.intercept_check";

    /// <summary>The divisor of a midpoint.</summary>
    private const double MidpointDivisor = 2d;

    private readonly FleetDbContext _dbContext;
    private readonly FleetFlightService _flights;
    private readonly DetectionRangeService _detection;
    private readonly IAttackRules _rules;
    private readonly IBattleStart _battles;
    private readonly IEventScheduler _scheduler;
    private readonly IGameClock _clock;

    /// <summary>
    /// Initializes a new instance of the <see cref="InterceptService"/> class.
    /// </summary>
    /// <param name="dbContext">The fleet context.</param>
    /// <param name="flights">The places of the fleets.</param>
    /// <param name="detection">The detection range.</param>
    /// <param name="rules">The rules of an attack.</param>
    /// <param name="battles">Opens the battle.</param>
    /// <param name="scheduler">The event scheduler.</param>
    /// <param name="clock">The game clock.</param>
    public InterceptService(
        FleetDbContext dbContext,
        FleetFlightService flights,
        DetectionRangeService detection,
        IAttackRules rules,
        IBattleStart battles,
        IEventScheduler scheduler,
        IGameClock clock)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(flights);
        ArgumentNullException.ThrowIfNull(detection);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(battles);
        ArgumentNullException.ThrowIfNull(scheduler);
        ArgumentNullException.ThrowIfNull(clock);

        _dbContext = dbContext;
        _flights = flights;
        _detection = detection;
        _rules = rules;
        _battles = battles;
        _scheduler = scheduler;
        _clock = clock;
    }

    /// <summary>
    /// The key of one pair. The order of the identifiers does not matter.
    /// </summary>
    /// <param name="leftFleetId">One fleet.</param>
    /// <param name="rightFleetId">The other fleet.</param>
    /// <returns>The key.</returns>
    public static string CheckDedupe(long leftFleetId, long rightFleetId)
    {
        long lower = Math.Min(leftFleetId, rightFleetId);
        long higher = Math.Max(leftFleetId, rightFleetId);

        return "intercept:"
            + lower.ToString(CultureInfo.InvariantCulture)
            + ":"
            + higher.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Checks the fleets a flight can meet. Already inside the range, the battle opens now.
    /// </summary>
    /// <param name="fleetId">The fleet that started to fly.</param>
    /// <param name="now">The moment.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A task that completes when the checks are planned.</returns>
    public async Task OnFlightStartedAsync(long fleetId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        FleetEntity? fleet = await _dbContext.Fleets
            .AsNoTracking()
            .SingleOrDefaultAsync(entry => entry.Id == fleetId, cancellationToken)
            .ConfigureAwait(false);

        if (fleet is null || fleet.StateCode == FleetStates.InCombat)
        {
            return;
        }

        await CancelChecksAsync(fleetId, cancellationToken).ConfigureAwait(false);
        await ConsiderSectorAsync(fleet, now, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Checks the fleets around a fleet that has just arrived and still holds the stance.
    /// </summary>
    /// <param name="fleet">The fleet.</param>
    /// <param name="now">The moment.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A task that completes when a battle in range is opened.</returns>
    public Task OnStationedAsync(FleetEntity fleet, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(fleet);

        return fleet.StateCode == FleetStates.InCombat
            ? Task.CompletedTask
            : ConsiderSectorAsync(fleet, now, cancellationToken);
    }

    /// <summary>
    /// Runs one planned check again. The battle opens only when the fleets are still in range.
    /// </summary>
    /// <param name="fleetAId">One fleet.</param>
    /// <param name="fleetBId">The other fleet.</param>
    /// <param name="now">The moment of the check.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A task that completes when the check is done.</returns>
    public async Task OnCheckAsync(long fleetAId, long fleetBId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        List<SectorFleet> rows = await LoadPairAsync(fleetAId, fleetBId, cancellationToken).ConfigureAwait(false);
        SectorFleet? left = rows.FirstOrDefault(entry => entry.FleetId == fleetAId);
        SectorFleet? right = rows.FirstOrDefault(entry => entry.FleetId == fleetBId);

        if (left is null || right is null)
        {
            return;
        }

        await ConsiderPairAsync(left, right, now, scheduleLater: false, [], cancellationToken).ConfigureAwait(false);
    }

    private async Task ConsiderSectorAsync(FleetEntity fleet, DateTimeOffset now, CancellationToken cancellationToken)
    {
        List<SectorFleet> rows = await LoadSectorAsync(fleet.SectorId, cancellationToken).ConfigureAwait(false);

        if (rows.All(entry => entry.FleetId != fleet.Id))
        {
            rows.Add(await LoadOneAsync(fleet, cancellationToken).ConfigureAwait(false));
        }

        HashSet<long> engaged = [];
        SectorFleet self = rows.First(entry => entry.FleetId == fleet.Id);

        foreach (SectorFleet other in rows)
        {
            if (other.FleetId == fleet.Id || engaged.Contains(other.FleetId))
            {
                continue;
            }

            bool opened = await ConsiderPairAsync(self, other, now, scheduleLater: true, engaged, cancellationToken)
                .ConfigureAwait(false);

            if (opened)
            {
                engaged.Add(fleet.Id);
                engaged.Add(other.FleetId);
            }
        }
    }

    private async Task<bool> ConsiderPairAsync(
        SectorFleet left,
        SectorFleet right,
        DateTimeOffset now,
        bool scheduleLater,
        HashSet<long> engaged,
        CancellationToken cancellationToken)
    {
        if (left.StateCode == FleetStates.InCombat
            || right.StateCode == FleetStates.InCombat
            || engaged.Contains(left.FleetId)
            || engaged.Contains(right.FleetId)
            || string.Equals(left.PlayerId, right.PlayerId, StringComparison.Ordinal))
        {
            return false;
        }

        bool leftHolds = left.Intercepts;
        bool rightHolds = right.Intercepts;

        if (!leftHolds && !rightHolds)
        {
            return false;
        }

        long attackerId = leftHolds && rightHolds
            ? Math.Min(left.FleetId, right.FleetId)
            : leftHolds ? left.FleetId : right.FleetId;
        long defenderId = attackerId == left.FleetId ? right.FleetId : left.FleetId;
        SectorFleet attacker = attackerId == left.FleetId ? left : right;
        SectorFleet defender = attackerId == left.FleetId ? right : left;

        AttackVerdict verdict = await _rules
            .CanAttackAsync(attacker.PlayerId, defender.PlayerId, defender.SectorId, cancellationToken)
            .ConfigureAwait(false);

        if (!verdict.Allowed)
        {
            return false;
        }

        IReadOnlyDictionary<long, DetectionRangeService.FleetSensor> sensors = await _detection
            .ReadAsync([left.FleetId, right.FleetId], cancellationToken)
            .ConfigureAwait(false);
        double range = DetectionRangeService.Range(sensors, attackerId, defenderId);

        if (range <= 0d)
        {
            return false;
        }

        UniformMotion attackerMotion = MotionOf(attacker, now);
        UniformMotion defenderMotion = MotionOf(defender, now);
        MotionPoint attackerNow = attackerMotion.At(now);
        MotionPoint defenderNow = defenderMotion.At(now);

        if (attackerNow.DistanceTo(defenderNow) <= range)
        {
            await OpenAsync(attacker, defender, attackerNow, defenderNow, now, cancellationToken).ConfigureAwait(false);

            return true;
        }

        if (!scheduleLater)
        {
            return false;
        }

        double? approach = InterceptCalculator.ClosestApproachSeconds(attackerMotion, defenderMotion, now);

        if (approach is not { } seconds)
        {
            return false;
        }

        DateTimeOffset at = now.AddSeconds(seconds);
        MotionPoint attackerThen = attackerMotion.At(at);
        MotionPoint defenderThen = defenderMotion.At(at);

        if (attackerThen.DistanceTo(defenderThen) > range)
        {
            return false;
        }

        InterceptCheckPayload payload = new(left.FleetId, right.FleetId);

        await _scheduler.ScheduleAsync(
            new ScheduledEventRequest(
                defender.SectorId,
                CheckEventType,
                at,
                JsonSerializer.Serialize(payload),
                CheckDedupe(left.FleetId, right.FleetId)),
            cancellationToken).ConfigureAwait(false);

        return false;
    }

    private async Task OpenAsync(
        SectorFleet attacker,
        SectorFleet defender,
        MotionPoint attackerPoint,
        MotionPoint defenderPoint,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        MotionPoint meeting = new(
            (attackerPoint.X + defenderPoint.X) / MidpointDivisor,
            (attackerPoint.Y + defenderPoint.Y) / MidpointDivisor,
            (attackerPoint.Z + defenderPoint.Z) / MidpointDivisor);

        await PlaceAsync(attacker.FleetId, meeting, defender.SectorId, cancellationToken).ConfigureAwait(false);
        await PlaceAsync(defender.FleetId, meeting, defender.SectorId, cancellationToken).ConfigureAwait(false);

        await _battles.CreateBattleAsync(
            new CreateBattleRequest(
                attacker.FleetId,
                defender.FleetId,
                meeting.X,
                meeting.Y,
                meeting.Z,
                defender.SectorId,
                defenderPoint.X - attackerPoint.X,
                defenderPoint.Y - attackerPoint.Y,
                defenderPoint.Z - attackerPoint.Z),
            cancellationToken).ConfigureAwait(false);

        _ = now;
    }

    private async Task PlaceAsync(long fleetId, MotionPoint point, int sectorId, CancellationToken cancellationToken)
    {
        FleetEntity? fleet = await _dbContext.Fleets
            .SingleOrDefaultAsync(entry => entry.Id == fleetId, cancellationToken)
            .ConfigureAwait(false);

        if (fleet is null)
        {
            return;
        }

        fleet.PositionX = point.X;
        fleet.PositionY = point.Y;
        fleet.PositionZ = point.Z;
        fleet.SectorId = sectorId;
    }

    private async Task CancelChecksAsync(long fleetId, CancellationToken cancellationToken)
    {
        string id = fleetId.ToString(CultureInfo.InvariantCulture);

        await _scheduler.CancelPendingContainingAsync(CheckEventType, "\"FleetAId\":" + id + ",", cancellationToken).ConfigureAwait(false);
        await _scheduler.CancelPendingContainingAsync(CheckEventType, "\"FleetAId\":" + id + "}", cancellationToken).ConfigureAwait(false);
        await _scheduler.CancelPendingContainingAsync(CheckEventType, "\"FleetBId\":" + id + ",", cancellationToken).ConfigureAwait(false);
        await _scheduler.CancelPendingContainingAsync(CheckEventType, "\"FleetBId\":" + id + "}", cancellationToken).ConfigureAwait(false);
    }

    private async Task<List<SectorFleet>> LoadSectorAsync(int sectorId, CancellationToken cancellationToken)
    {
        var rows = await (
                from fleet in _dbContext.Fleets.AsNoTracking()
                join flight in _dbContext.FleetFlights.AsNoTracking() on fleet.Id equals flight.FleetId into flights
                from flight in flights.DefaultIfEmpty()
                where fleet.SectorId == sectorId
                    || (flight != null && (flight.FromSectorId == sectorId || flight.ToSectorId == sectorId))
                select new { fleet, flight })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return await WithStanceAsync(Pairs(rows.Select(row => (row.fleet, row.flight))), cancellationToken).ConfigureAwait(false);
    }

    private async Task<List<SectorFleet>> LoadPairAsync(long leftId, long rightId, CancellationToken cancellationToken)
    {
        long[] ids = [leftId, rightId];
        var rows = await (
                from fleet in _dbContext.Fleets.AsNoTracking()
                join flight in _dbContext.FleetFlights.AsNoTracking() on fleet.Id equals flight.FleetId into flights
                from flight in flights.DefaultIfEmpty()
                where ids.Contains(fleet.Id)
                select new { fleet, flight })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return await WithStanceAsync(Pairs(rows.Select(row => (row.fleet, row.flight))), cancellationToken).ConfigureAwait(false);
    }

    private static List<(FleetEntity Fleet, FleetFlightEntity? Flight)> Pairs(
        IEnumerable<(FleetEntity Fleet, FleetFlightEntity Flight)> rows) =>
        [.. rows.Select(row => (row.Fleet, (FleetFlightEntity?)row.Flight))];

    private async Task<SectorFleet> LoadOneAsync(FleetEntity fleet, CancellationToken cancellationToken)
    {
        FleetFlightEntity? flight = await _dbContext.FleetFlights.AsNoTracking()
            .SingleOrDefaultAsync(entry => entry.FleetId == fleet.Id, cancellationToken)
            .ConfigureAwait(false);
        List<SectorFleet> rows = await WithStanceAsync([(fleet, flight)], cancellationToken).ConfigureAwait(false);

        return rows[0];
    }

    private async Task<List<SectorFleet>> WithStanceAsync(
        List<(FleetEntity Fleet, FleetFlightEntity? Flight)> rows,
        CancellationToken cancellationToken)
    {
        long[] ids = [.. rows.Select(row => row.Fleet.Id).Distinct()];
        var plans = await _dbContext.FlightPlans.AsNoTracking()
            .Where(plan => ids.Contains(plan.FleetId))
            .Select(plan => new { plan.FleetId, plan.Intercept, plan.StateCode })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        Dictionary<long, bool> stance = plans.ToDictionary(
            plan => plan.FleetId,
            plan => plan.Intercept && !string.Equals(plan.StateCode, FlightPlanStates.Draft, StringComparison.Ordinal));

        List<SectorFleet> loaded = [];

        foreach ((FleetEntity fleet, FleetFlightEntity? flight) in rows)
        {
            MotionPoint? parked = await ParkedAsync(fleet, flight, cancellationToken).ConfigureAwait(false);

            loaded.Add(new SectorFleet(
                fleet.Id,
                fleet.PlayerId,
                fleet.SectorId,
                fleet.StateCode,
                stance.GetValueOrDefault(fleet.Id),
                flight,
                parked));
        }

        return loaded;
    }

    private async Task<MotionPoint?> ParkedAsync(
        FleetEntity fleet,
        FleetFlightEntity? flight,
        CancellationToken cancellationToken)
    {
        if (flight is not null)
        {
            return null;
        }

        WorldPlaceDto? place = await _flights
            .CurrentPlaceAsync(fleet, null, _clock.GameNow, cancellationToken)
            .ConfigureAwait(false);

        return place is null ? new MotionPoint(0d, 0d, 0d) : new MotionPoint(place.X, place.Y, place.Z);
    }

    private static UniformMotion MotionOf(SectorFleet fleet, DateTimeOffset now)
    {
        if (fleet.Flight is not null)
        {
            return FleetMotions.FromFlight(fleet.Flight);
        }

        MotionPoint parked = fleet.Parked ?? new MotionPoint(0d, 0d, 0d);

        return FleetMotions.Stationary(parked, now);
    }

    private sealed record SectorFleet(
        long FleetId,
        string PlayerId,
        int SectorId,
        string StateCode,
        bool Intercepts,
        FleetFlightEntity? Flight,
        MotionPoint? Parked);
}

/// <summary>
/// The body of a check of two fleets.
/// </summary>
/// <param name="FleetAId">One fleet.</param>
/// <param name="FleetBId">The other fleet.</param>
public sealed record InterceptCheckPayload(long FleetAId, long FleetBId);
