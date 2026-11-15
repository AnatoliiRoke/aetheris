using Aetheris.Fleet;
using Aetheris.Fleet.Api;

namespace Aetheris.Combat.Services;

/// <summary>
/// The fleets, the ships, the formations and the holds a battle reads (task 00074). A real fleet answers from the fleet module; a fleet of a
/// training battle (a negative identifier) answers from its session, which is the only place it exists.
/// </summary>
public interface ICombatFleets
{
    /// <summary>Reads fleets with their ships; a fleet that does not exist is skipped.</summary>
    /// <param name="fleetIds">The fleets.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The fleets.</returns>
    Task<IReadOnlyList<BattleFleetDto>> GetBattleFleetsAsync(IReadOnlyCollection<long> fleetIds, CancellationToken cancellationToken = default);

    /// <summary>Reads ships with their stacks; a ship that does not exist is skipped.</summary>
    /// <param name="shipIds">The ships.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The ships.</returns>
    Task<IReadOnlyList<BattleShipDto>> GetBattleShipsAsync(IReadOnlyCollection<long> shipIds, CancellationToken cancellationToken = default);

    /// <summary>Reads the formations of a fleet.</summary>
    /// <param name="fleetId">The fleet.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The formations.</returns>
    Task<IReadOnlyList<BattleFormationDto>> GetBattleFormationsAsync(long fleetId, CancellationToken cancellationToken = default);

    /// <summary>Reads the hold of a fleet.</summary>
    /// <param name="fleetId">The fleet.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The hold.</returns>
    Task<BattleHoldDto> GetBattleHoldAsync(long fleetId, CancellationToken cancellationToken = default);

    /// <summary>Saves a formation of a fleet.</summary>
    /// <param name="fleetId">The fleet.</param>
    /// <param name="formationId">The formation.</param>
    /// <param name="input">What to write.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A task that completes when the formation is saved.</returns>
    Task SaveBattleFormationAsync(long fleetId, long formationId, SaveBattleFormationInput input, CancellationToken cancellationToken = default);
}

/// <summary>
/// The fleets of the battles: the real ones from the fleet module, the training ones from their session.
/// </summary>
public sealed class CombatFleets : ICombatFleets
{
    private readonly IFleetModule _fleets;
    private readonly TrainingStore _training;

    /// <summary>
    /// Initializes a new instance of the <see cref="CombatFleets"/> class.
    /// </summary>
    /// <param name="fleets">The fleet module.</param>
    /// <param name="training">The training sessions.</param>
    public CombatFleets(IFleetModule fleets, TrainingStore training)
    {
        ArgumentNullException.ThrowIfNull(fleets);
        ArgumentNullException.ThrowIfNull(training);

        _fleets = fleets;
        _training = training;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<BattleFleetDto>> GetBattleFleetsAsync(IReadOnlyCollection<long> fleetIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(fleetIds);

        long[] real = [.. fleetIds.Where(id => !TrainingIds.IsTraining(id))];
        long[] virtualIds = [.. fleetIds.Where(TrainingIds.IsTraining)];
        IReadOnlyList<BattleFleetDto> found = real.Length == 0 ? [] : await _fleets.GetBattleFleetsAsync(real, cancellationToken).ConfigureAwait(false);

        if (virtualIds.Length == 0)
        {
            return found;
        }

        List<BattleFleetDto> fleets = [.. found];

        foreach (long id in virtualIds.Distinct())
        {
            TrainingFleetData? data = await _training.FleetAsync(id, cancellationToken).ConfigureAwait(false);

            if (data is not null)
            {
                fleets.Add(data.Fleet);
            }
        }

        return [.. fleets.OrderBy(fleet => fleet.FleetId)];
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<BattleShipDto>> GetBattleShipsAsync(IReadOnlyCollection<long> shipIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(shipIds);

        long[] real = [.. shipIds.Where(id => !TrainingIds.IsTraining(id))];
        IReadOnlyList<BattleShipDto> found = real.Length == 0 ? [] : await _fleets.GetBattleShipsAsync(real, cancellationToken).ConfigureAwait(false);
        long[] virtualIds = [.. shipIds.Where(TrainingIds.IsTraining)];

        if (virtualIds.Length == 0)
        {
            return found;
        }

        List<BattleShipDto> ships = [.. found];

        foreach (IGrouping<long, long> session in virtualIds.Distinct().GroupBy(TrainingIds.SessionOfShip))
        {
            HashSet<long> wanted = [.. session];
            TrainingSnapshot? snapshot = await _training.SnapshotAsync(session.Key, cancellationToken).ConfigureAwait(false);

            if (snapshot is not null)
            {
                ships.AddRange(snapshot.Fleets.SelectMany(fleet => fleet.Ships).Where(ship => wanted.Contains(ship.ShipId)));
            }
        }

        return [.. ships.OrderBy(ship => ship.ShipId)];
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<BattleFormationDto>> GetBattleFormationsAsync(long fleetId, CancellationToken cancellationToken = default)
    {
        if (!TrainingIds.IsTraining(fleetId))
        {
            return await _fleets.GetBattleFormationsAsync(fleetId, cancellationToken).ConfigureAwait(false);
        }

        return (await _training.FleetAsync(fleetId, cancellationToken).ConfigureAwait(false))?.Formations ?? [];
    }

    /// <inheritdoc />
    public async Task<BattleHoldDto> GetBattleHoldAsync(long fleetId, CancellationToken cancellationToken = default)
    {
        if (!TrainingIds.IsTraining(fleetId))
        {
            return await _fleets.GetBattleHoldAsync(fleetId, cancellationToken).ConfigureAwait(false);
        }

        TrainingFleetData? data = await _training.FleetAsync(fleetId, cancellationToken).ConfigureAwait(false);

        return data?.Hold ?? new BattleHoldDto(fleetId, [], []);
    }

    /// <inheritdoc />
    public Task SaveBattleFormationAsync(long fleetId, long formationId, SaveBattleFormationInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);

        return TrainingIds.IsTraining(fleetId)
            ? _training.SaveFormationAsync(fleetId, formationId, input, cancellationToken)
            : _fleets.SaveBattleFormationAsync(fleetId, formationId, input, cancellationToken);
    }
}
