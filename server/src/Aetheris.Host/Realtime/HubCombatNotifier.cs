using Aetheris.Combat.Services;
using Aetheris.Core.Data;
using Aetheris.Host.Commands;
using Microsoft.AspNetCore.SignalR;

namespace Aetheris.Host.Realtime;

/// <summary>
/// Sends the events of a battle to the players who stand in it (task 00065), over the group every player
/// joins when the connection opens.
/// </summary>
/// <remarks>
/// The event goes out only after the transaction that changed the battle is committed, so a client that
/// reads the battle on the event never sees the old state. The event is not put in the queue of the
/// publisher, which nobody reads: it only takes a sequence number from it.
/// </remarks>
public sealed class HubCombatNotifier : ICombatNotifier
{
    private readonly IHubContext<GameHub> _hub;
    private readonly GameEventPublisher _publisher;
    private readonly IDatabaseSession _session;

    /// <summary>
    /// Initializes a new instance of the <see cref="HubCombatNotifier"/> class.
    /// </summary>
    /// <param name="hub">The hub of the game.</param>
    /// <param name="publisher">The publisher that numbers the events.</param>
    /// <param name="session">The connection of the request, for the moment of the commit.</param>
    public HubCombatNotifier(IHubContext<GameHub> hub, GameEventPublisher publisher, IDatabaseSession session)
    {
        ArgumentNullException.ThrowIfNull(hub);
        ArgumentNullException.ThrowIfNull(publisher);
        ArgumentNullException.ThrowIfNull(session);

        _hub = hub;
        _publisher = publisher;
        _session = session;
    }

    /// <inheritdoc />
    public async Task NotifyAsync(IReadOnlyCollection<string> playerIds, string type, string payload, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(playerIds);
        ArgumentException.ThrowIfNullOrEmpty(type);

        if (playerIds.Count == 0)
        {
            return;
        }

        string[] groups = [.. playerIds.Select(playerId => GameHub.GroupName(PlayerObjectResolver.Type, playerId))];

        async Task SendAsync()
        {
            GameEventEnvelope envelope = new(_publisher.NextSeq(), type, payload, DateTimeOffset.UtcNow);

            await _hub.Clients.Groups(groups).SendAsync(GameEventPublisher.ReceiveMethod, envelope).ConfigureAwait(false);
        }

        if (_session.CurrentTransaction is null)
        {
            await SendAsync().ConfigureAwait(false);

            return;
        }

        _session.OnCommitted(SendAsync);
    }
}
