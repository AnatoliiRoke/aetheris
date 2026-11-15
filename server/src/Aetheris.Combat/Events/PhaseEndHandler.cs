using System.Text.Json;
using Aetheris.Combat.Data;
using Aetheris.Combat.Services;
using Aetheris.Core.Scheduling;

namespace Aetheris.Combat.Events;

/// <summary>
/// Ends a phase of a battle when the scheduler runs the event of that phase (task 00065). An event of a
/// phase that is already over does nothing: the service compares the phase and the cycle of the event
/// with the ones of the battle.
/// </summary>
public sealed class PhaseEndHandler : IScheduledEventHandler
{
    private readonly CombatCycleService _cycles;
    private readonly CombatUnitOfWork _unitOfWork;

    /// <summary>
    /// Initializes a new instance of the <see cref="PhaseEndHandler"/> class.
    /// </summary>
    /// <param name="cycles">The life of a battle.</param>
    /// <param name="unitOfWork">The unit of the transaction.</param>
    public PhaseEndHandler(CombatCycleService cycles, CombatUnitOfWork unitOfWork)
    {
        ArgumentNullException.ThrowIfNull(cycles);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        _cycles = cycles;
        _unitOfWork = unitOfWork;
    }

    /// <inheritdoc />
    public string EventType => CombatCycleService.PhaseEndEventType;

    /// <inheritdoc />
    public Task HandleAsync(ScheduledEvent scheduledEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(scheduledEvent);

        PhaseEndPayload? payload = JsonSerializer.Deserialize<PhaseEndPayload>(scheduledEvent.Payload);

        if (payload is null)
        {
            return Task.CompletedTask;
        }

        return _unitOfWork.RunAsync(
            async () =>
            {
                await _cycles.AdvanceAsync(payload, cancellationToken).ConfigureAwait(false);

                return 0;
            },
            cancellationToken);
    }
}
