using System.Text.Json;
using Aetheris.Core.Scheduling;
using Aetheris.Fleet.Data;
using Aetheris.Fleet.Services;

namespace Aetheris.Fleet.Events;

/// <summary>
/// Opens a battle at the closest approach of two fleets, when one of them still holds the stance
/// (task 00064).
/// </summary>
public sealed class InterceptCheckHandler : IScheduledEventHandler
{
    private readonly FleetUnitOfWork _unitOfWork;
    private readonly InterceptService _intercept;

    /// <summary>
    /// Initializes a new instance of the <see cref="InterceptCheckHandler"/> class.
    /// </summary>
    /// <param name="unitOfWork">The unit of the transaction.</param>
    /// <param name="intercept">The stance.</param>
    public InterceptCheckHandler(FleetUnitOfWork unitOfWork, InterceptService intercept)
    {
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(intercept);

        _unitOfWork = unitOfWork;
        _intercept = intercept;
    }

    /// <inheritdoc />
    public string EventType => InterceptService.CheckEventType;

    /// <inheritdoc />
    public Task HandleAsync(ScheduledEvent scheduledEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(scheduledEvent);

        InterceptCheckPayload? payload = JsonSerializer.Deserialize<InterceptCheckPayload>(scheduledEvent.Payload);

        if (payload is null)
        {
            return Task.CompletedTask;
        }

        return _unitOfWork.RunAsync(
            async () =>
            {
                await _intercept
                    .OnCheckAsync(payload.FleetAId, payload.FleetBId, scheduledEvent.RunAt, cancellationToken)
                    .ConfigureAwait(false);

                return 0;
            },
            cancellationToken);
    }
}
