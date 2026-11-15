using System.Text.Json;
using Aetheris.Combat.Services;
using Aetheris.Core.Scheduling;

namespace Aetheris.Combat.Events;

/// <summary>
/// Removes a training session that nobody touched for the time of the settings (task 00074).
/// </summary>
public sealed class TrainingExpireHandler : IScheduledEventHandler
{
    private readonly TrainingService _training;

    /// <summary>
    /// Initializes a new instance of the <see cref="TrainingExpireHandler"/> class.
    /// </summary>
    /// <param name="training">The training sessions.</param>
    public TrainingExpireHandler(TrainingService training)
    {
        ArgumentNullException.ThrowIfNull(training);

        _training = training;
    }

    /// <inheritdoc />
    public string EventType => TrainingService.ExpireEventType;

    /// <inheritdoc />
    public Task HandleAsync(ScheduledEvent scheduledEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(scheduledEvent);

        TrainingExpirePayload? payload = JsonSerializer.Deserialize<TrainingExpirePayload>(scheduledEvent.Payload);

        return payload is null ? Task.CompletedTask : _training.ExpireAsync(payload.SessionId, scheduledEvent.RunAt, cancellationToken);
    }
}
