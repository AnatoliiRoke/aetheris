using System.Text.Json;
using Aetheris.Core.Scheduling;
using Aetheris.Fleet.Abstractions;
using Aetheris.Fleet.Data;
using Aetheris.Fleet.Data.Entities;
using Aetheris.Fleet.Services;
using Microsoft.EntityFrameworkCore;

namespace Aetheris.Fleet.Events;

/// <summary>
/// Opens the battle when an attacker reaches the meeting (task 00064).
/// </summary>
public sealed class AttackContactHandler : IScheduledEventHandler
{
    private readonly FleetDbContext _dbContext;
    private readonly FleetUnitOfWork _unitOfWork;
    private readonly AttackOrderService _attacks;
    private readonly EngagementPauseService _pause;
    private readonly IBattleStart _battles;

    /// <summary>
    /// Initializes a new instance of the <see cref="AttackContactHandler"/> class.
    /// </summary>
    /// <param name="dbContext">The fleet context.</param>
    /// <param name="unitOfWork">The unit of the transaction.</param>
    /// <param name="attacks">The courses of the attacks.</param>
    /// <param name="pause">Stops an attack that can no longer be flown.</param>
    /// <param name="battles">Opens the battle.</param>
    public AttackContactHandler(
        FleetDbContext dbContext,
        FleetUnitOfWork unitOfWork,
        AttackOrderService attacks,
        EngagementPauseService pause,
        IBattleStart battles)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(attacks);
        ArgumentNullException.ThrowIfNull(pause);
        ArgumentNullException.ThrowIfNull(battles);

        _dbContext = dbContext;
        _unitOfWork = unitOfWork;
        _attacks = attacks;
        _pause = pause;
        _battles = battles;
    }

    /// <inheritdoc />
    public string EventType => AttackOrderService.ContactEventType;

    /// <inheritdoc />
    public Task HandleAsync(ScheduledEvent scheduledEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(scheduledEvent);

        AttackContactPayload? payload = JsonSerializer.Deserialize<AttackContactPayload>(scheduledEvent.Payload);

        if (payload is null)
        {
            return Task.CompletedTask;
        }

        return _unitOfWork.RunAsync(
            async () =>
            {
                FleetEntity? attacker = await _dbContext.Fleets
                    .SingleOrDefaultAsync(entry => entry.Id == payload.AttackerFleetId, cancellationToken)
                    .ConfigureAwait(false);
                FleetEntity? target = await _dbContext.Fleets.AsNoTracking()
                    .SingleOrDefaultAsync(entry => entry.Id == payload.TargetFleetId, cancellationToken)
                    .ConfigureAwait(false);

                if (attacker is null || target is null || attacker.StateCode == FleetStates.InCombat)
                {
                    return 0;
                }

                FlightPlanEntity? plan = await _dbContext.FlightPlans
                    .Include(entry => entry.OrderIds)
                    .SingleOrDefaultAsync(entry => entry.FleetId == attacker.Id, cancellationToken)
                    .ConfigureAwait(false);
                FlightPlanOrderEntity? order = plan?.OrderIds
                    .FirstOrDefault(entry => entry.TypeCode == FlightOrderTypes.Attack && entry.Position == plan.CurrentPosition);

                if (plan is null || order is null)
                {
                    return 0;
                }

                AttackCourse course = await _attacks
                    .CourseAsync(attacker, order, scheduledEvent.RunAt, cancellationToken)
                    .ConfigureAwait(false);

                if (!course.Ready || course.Destination is null)
                {
                    await _pause
                        .PauseWithReasonAsync(attacker, course.BlockCode ?? FleetErrorCodes.LostTarget, scheduledEvent.RunAt, cancellationToken)
                        .ConfigureAwait(false);

                    return 0;
                }

                if (course.MeetAt > scheduledEvent.RunAt.AddSeconds(AttackOrderService.ContactSlackSeconds))
                {
                    await _attacks.RescheduleAsync(attacker.Id, course, cancellationToken).ConfigureAwait(false);

                    return 0;
                }

                attacker.PositionX = course.Destination.X;
                attacker.PositionY = course.Destination.Y;
                attacker.PositionZ = course.Destination.Z;
                attacker.SectorId = course.Destination.SectorId;

                await _battles.CreateBattleAsync(
                    new CreateBattleRequest(
                        attacker.Id,
                        target.Id,
                        course.Destination.X,
                        course.Destination.Y,
                        course.Destination.Z,
                        course.Destination.SectorId,
                        course.ApproachX,
                        course.ApproachY,
                        course.ApproachZ),
                    cancellationToken).ConfigureAwait(false);

                return 0;
            },
            cancellationToken);
    }
}
