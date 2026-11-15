using System.Globalization;
using Aetheris.Core.Data;
using Aetheris.Core.Scheduling;
using Aetheris.Core.Time;
using Aetheris.Fleet.Abstractions;
using Aetheris.Fleet.Data;
using Aetheris.Fleet.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Aetheris.Fleet.Services;

/// <summary>
/// Stops the orders of a fleet that entered a battle (task 00064).
/// </summary>
/// <remarks>
/// The plan is paused with <see cref="FlightPlanStates.PausedByCombat"/> and is not deleted.
/// Pending events of the orders are cancelled. The event of the end of a combat phase is not one
/// of them. The flight row is removed without moving the fleet: the caller has already put it at
/// the meeting.
/// </remarks>
public sealed class EngagementPauseService : IEngagementPause
{
    /// <summary>The pause code of a plan whose fleet came out of a battle.</summary>
    public const string BattleFinishedPauseCode = "battle_finished";

    private readonly FleetDbContext _dbContext;
    private readonly IEventScheduler _scheduler;
    private readonly IGameClock _clock;
    private readonly IDatabaseSession _session;

    /// <summary>
    /// Initializes a new instance of the <see cref="EngagementPauseService"/> class.
    /// </summary>
    /// <param name="dbContext">The fleet context.</param>
    /// <param name="scheduler">The event scheduler.</param>
    /// <param name="clock">The game clock.</param>
    public EngagementPauseService(FleetDbContext dbContext, IEventScheduler scheduler, IGameClock clock, IDatabaseSession session)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(scheduler);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(session);

        _dbContext = dbContext;
        _scheduler = scheduler;
        _clock = clock;
        _session = session;
    }

    /// <inheritdoc />
    public async Task PauseForBattleAsync(long fleetId, CancellationToken cancellationToken)
    {
        // The battle module calls this inside its own transaction. The context of the fleets
        // joins that transaction itself and saves its rows, so the caller never touches the
        // fleet tables; a caller that already holds the fleet unit keeps its own transaction.
        bool enlisted = _dbContext.Database.CurrentTransaction is null && _session.CurrentTransaction is not null;

        if (enlisted)
        {
            await _dbContext.Database.UseTransactionAsync(_session.CurrentTransaction, cancellationToken).ConfigureAwait(false);
        }

        try
        {
            await PauseCoreAsync(fleetId, cancellationToken).ConfigureAwait(false);
            await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            if (enlisted)
            {
                await _dbContext.Database.UseTransactionAsync(null, CancellationToken.None).ConfigureAwait(false);
            }
        }
    }

    /// <inheritdoc />
    public async Task ResumeAfterBattleAsync(long fleetId, CancellationToken cancellationToken)
    {
        bool enlisted = _dbContext.Database.CurrentTransaction is null && _session.CurrentTransaction is not null;

        if (enlisted)
        {
            await _dbContext.Database.UseTransactionAsync(_session.CurrentTransaction, cancellationToken).ConfigureAwait(false);
        }

        try
        {
            FleetEntity? fleet = await _dbContext.Fleets
                .SingleOrDefaultAsync(entry => entry.Id == fleetId, cancellationToken)
                .ConfigureAwait(false);

            if (fleet is not null && string.Equals(fleet.StateCode, FleetStates.InCombat, StringComparison.Ordinal))
            {
                fleet.StateCode = FleetStates.Stationed;

                FlightPlanEntity? plan = await _dbContext.FlightPlans
                    .SingleOrDefaultAsync(entry => entry.FleetId == fleetId, cancellationToken)
                    .ConfigureAwait(false);

                if (plan is not null)
                {
                    plan.StateCode = FlightPlanStates.Paused;
                    plan.PauseCode = BattleFinishedPauseCode;
                    plan.UpdatedAt = _clock.GameNow;
                    plan.Version++;
                }

                await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            if (enlisted)
            {
                await _dbContext.Database.UseTransactionAsync(null, CancellationToken.None).ConfigureAwait(false);
            }
        }
    }

    private async Task PauseCoreAsync(long fleetId, CancellationToken cancellationToken)
    {
        FleetEntity? fleet = await _dbContext.Fleets
            .SingleOrDefaultAsync(entry => entry.Id == fleetId, cancellationToken)
            .ConfigureAwait(false);

        if (fleet is null)
        {
            return;
        }

        fleet.StateCode = FleetStates.InCombat;

        FlightPlanEntity? plan = await _dbContext.FlightPlans
            .SingleOrDefaultAsync(entry => entry.FleetId == fleetId, cancellationToken)
            .ConfigureAwait(false);

        if (plan is not null && !string.Equals(plan.StateCode, FlightPlanStates.PausedByCombat, StringComparison.Ordinal))
        {
            plan.StateCode = FlightPlanStates.PausedByCombat;
            plan.UpdatedAt = _clock.GameNow;
            plan.Version++;
        }

        FleetFlightEntity? flight = await _dbContext.FleetFlights
            .SingleOrDefaultAsync(entry => entry.FleetId == fleetId, cancellationToken)
            .ConfigureAwait(false);

        if (flight is not null)
        {
            await _scheduler
                .CancelPendingAsync(
                    FlightPlanRunner.ArrivalEventType + ":" + flight.Id.ToString(CultureInfo.InvariantCulture),
                    cancellationToken)
                .ConfigureAwait(false);
            _dbContext.FleetFlights.Remove(flight);
        }

        await CancelOrdersAsync(fleetId, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Stops a plan where it is, with a reason that is not a battle.
    /// </summary>
    /// <param name="fleet">The fleet. It is put at the point of its flight the time has reached.</param>
    /// <param name="code">The reason, <see cref="FleetErrorCodes.LostTarget"/> or <see cref="FleetErrorCodes.Unreachable"/>.</param>
    /// <param name="now">The moment.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A task that completes when the plan is paused.</returns>
    public async Task PauseWithReasonAsync(FleetEntity fleet, string code, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(fleet);
        ArgumentException.ThrowIfNullOrEmpty(code);

        FleetFlightEntity? flight = await _dbContext.FleetFlights
            .SingleOrDefaultAsync(entry => entry.FleetId == fleet.Id, cancellationToken)
            .ConfigureAwait(false);

        if (flight is not null)
        {
            MotionPoint point = FleetMotions.FromFlight(flight).At(now);
            fleet.PositionX = point.X;
            fleet.PositionY = point.Y;
            fleet.PositionZ = point.Z;
            fleet.SectorId = flight.ToSectorId;
            await _scheduler
                .CancelPendingAsync(
                    FlightPlanRunner.ArrivalEventType + ":" + flight.Id.ToString(CultureInfo.InvariantCulture),
                    cancellationToken)
                .ConfigureAwait(false);
            _dbContext.FleetFlights.Remove(flight);
        }

        fleet.StateCode = FleetStates.Stationed;

        FlightPlanEntity? plan = await _dbContext.FlightPlans
            .SingleOrDefaultAsync(entry => entry.FleetId == fleet.Id, cancellationToken)
            .ConfigureAwait(false);

        if (plan is not null)
        {
            plan.StateCode = FlightPlanStates.Paused;
            plan.PauseCode = code;
            plan.UpdatedAt = now;
            plan.Version++;
        }

        List<FleetAttackWatchEntity> watches = await _dbContext.AttackWatches
            .Where(entry => entry.AttackerFleetId == fleet.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        _dbContext.AttackWatches.RemoveRange(watches);
        await CancelOrdersAsync(fleet.Id, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Drops the outgoing attack of a fleet that stopped its plan. Attacks aimed at the fleet stay:
    /// they recompute from the event of the changed course.
    /// </summary>
    /// <param name="fleetId">The fleet.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A task that completes when the outgoing meeting is cancelled.</returns>
    public async Task ReleaseOutgoingAsync(long fleetId, CancellationToken cancellationToken)
    {
        List<FleetAttackWatchEntity> watches = await _dbContext.AttackWatches
            .Where(entry => entry.AttackerFleetId == fleetId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        _dbContext.AttackWatches.RemoveRange(watches);

        string id = fleetId.ToString(CultureInfo.InvariantCulture);
        await _scheduler
            .CancelPendingContainingAsync(AttackOrderService.ContactEventType, "\"AttackerFleetId\":" + id + ",", cancellationToken)
            .ConfigureAwait(false);
        await _scheduler
            .CancelPendingContainingAsync(InterceptService.CheckEventType, "\"FleetAId\":" + id + ",", cancellationToken)
            .ConfigureAwait(false);
        await _scheduler
            .CancelPendingContainingAsync(InterceptService.CheckEventType, "\"FleetAId\":" + id + "}", cancellationToken)
            .ConfigureAwait(false);
        await _scheduler
            .CancelPendingContainingAsync(InterceptService.CheckEventType, "\"FleetBId\":" + id + ",", cancellationToken)
            .ConfigureAwait(false);
        await _scheduler
            .CancelPendingContainingAsync(InterceptService.CheckEventType, "\"FleetBId\":" + id + "}", cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task CancelOrdersAsync(long fleetId, CancellationToken cancellationToken)
    {
        string id = fleetId.ToString(CultureInfo.InvariantCulture);
        string[] eventTypes =
        [
            FlightPlanRunner.ArrivalEventType,
            FlightPlanRunner.WaitEventType,
            FlightPlanRunner.ScanEventType,
            FlightPlanRunner.ColonizeEventType,
            FleetExtractionCycleService.CycleEventType,
            AttackOrderService.ContactEventType,
            InterceptService.CheckEventType,
        ];

        foreach (string eventType in eventTypes)
        {
            await _scheduler.CancelPendingContainingAsync(eventType, "\"FleetId\":" + id + ",", cancellationToken).ConfigureAwait(false);
            await _scheduler.CancelPendingContainingAsync(eventType, "\"FleetId\":" + id + "}", cancellationToken).ConfigureAwait(false);
        }

        await _scheduler.CancelPendingContainingAsync(AttackOrderService.ContactEventType, "\"AttackerFleetId\":" + id + ",", cancellationToken).ConfigureAwait(false);
        await _scheduler.CancelPendingContainingAsync(AttackOrderService.ContactEventType, "\"TargetFleetId\":" + id + ",", cancellationToken).ConfigureAwait(false);
        await _scheduler.CancelPendingContainingAsync(InterceptService.CheckEventType, "\"FleetAId\":" + id + ",", cancellationToken).ConfigureAwait(false);
        await _scheduler.CancelPendingContainingAsync(InterceptService.CheckEventType, "\"FleetAId\":" + id + "}", cancellationToken).ConfigureAwait(false);
        await _scheduler.CancelPendingContainingAsync(InterceptService.CheckEventType, "\"FleetBId\":" + id + ",", cancellationToken).ConfigureAwait(false);
        await _scheduler.CancelPendingContainingAsync(InterceptService.CheckEventType, "\"FleetBId\":" + id + "}", cancellationToken).ConfigureAwait(false);
    }
}
