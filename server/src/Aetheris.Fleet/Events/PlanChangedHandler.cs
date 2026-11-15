using System.Text.Json;
using Aetheris.Core.Scheduling;
using Aetheris.Fleet.Data;
using Aetheris.Fleet.Services;

namespace Aetheris.Fleet.Events;

/// <summary>
/// Recomputes the attacks and the intercepts of a fleet whose course changed (task 00064).
/// </summary>
public sealed class PlanChangedHandler : IScheduledEventHandler
{
    private readonly FleetUnitOfWork _unitOfWork;
    private readonly PursuitService _pursuit;
    private readonly InterceptService _intercept;

    /// <summary>
    /// Initializes a new instance of the <see cref="PlanChangedHandler"/> class.
    /// </summary>
    /// <param name="unitOfWork">The unit of the transaction.</param>
    /// <param name="pursuit">The attacks aimed at the fleet.</param>
    /// <param name="intercept">The stance of the fleets around it.</param>
    public PlanChangedHandler(FleetUnitOfWork unitOfWork, PursuitService pursuit, InterceptService intercept)
    {
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(pursuit);
        ArgumentNullException.ThrowIfNull(intercept);

        _unitOfWork = unitOfWork;
        _pursuit = pursuit;
        _intercept = intercept;
    }

    /// <inheritdoc />
    public string EventType => PursuitService.PlanChangedEventType;

    /// <inheritdoc />
    public Task HandleAsync(ScheduledEvent scheduledEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(scheduledEvent);

        PlanChangedPayload? payload = JsonSerializer.Deserialize<PlanChangedPayload>(scheduledEvent.Payload);

        if (payload is null)
        {
            return Task.CompletedTask;
        }

        return _unitOfWork.RunAsync(
            async () =>
            {
                await _pursuit.RecomputeAsync(payload.FleetId, scheduledEvent.RunAt, cancellationToken).ConfigureAwait(false);
                await _intercept.OnFlightStartedAsync(payload.FleetId, scheduledEvent.RunAt, cancellationToken).ConfigureAwait(false);

                return 0;
            },
            cancellationToken);
    }
}
