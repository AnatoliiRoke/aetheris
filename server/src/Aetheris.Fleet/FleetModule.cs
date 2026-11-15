using Aetheris.Fleet.Api;
using Aetheris.Fleet.Services;

namespace Aetheris.Fleet;

/// <summary>
/// The implementation of <see cref="IFleetModule"/>.
/// </summary>
/// <remarks>
/// The module keeps the projects of the ships and the ships themselves in its own tables, so
/// it works on the context of the request (tasks 00038 and 00039).
/// </remarks>
public sealed class FleetModule : IFleetModule
{
    private readonly FleetBootstrapService _bootstrap;
    private readonly FleetFormationService _fleets;
    private readonly FleetBattleReadService _battleReads;
    private readonly BattleFormationService _battleFormations;

    /// <summary>
    /// Initializes a new instance of the <see cref="FleetModule"/> class.
    /// </summary>
    /// <param name="bootstrap">The preparation of the hull levels.</param>
    /// <param name="fleets">The fleets of the players.</param>
    /// <param name="battleReads">The reads the battles need.</param>
    /// <param name="battleFormations">The battle formations of the fleets.</param>
    public FleetModule(
        FleetBootstrapService bootstrap,
        FleetFormationService fleets,
        FleetBattleReadService battleReads,
        BattleFormationService battleFormations)
    {
        ArgumentNullException.ThrowIfNull(bootstrap);
        ArgumentNullException.ThrowIfNull(fleets);
        ArgumentNullException.ThrowIfNull(battleReads);
        ArgumentNullException.ThrowIfNull(battleFormations);

        _bootstrap = bootstrap;
        _fleets = fleets;
        _battleReads = battleReads;
        _battleFormations = battleFormations;
    }

    /// <inheritdoc />
    public string ModuleName => "Fleet";

    /// <inheritdoc />
    public Task<FleetBootstrapResult> EnsureAsync(CancellationToken cancellationToken = default) =>
        _bootstrap.EnsureAsync(cancellationToken);

    /// <inheritdoc />
    public Task LoseFleetAsync(long fleetId, CancellationToken cancellationToken = default) =>
        _fleets.LoseAsync(fleetId, cancellationToken);

    /// <inheritdoc />
    public Task<FleetFacts> GetFleetFactsAsync(string playerId, CancellationToken cancellationToken = default) =>
        _fleets.GetFactsAsync(playerId, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<BattleFleetDto>> GetBattleFleetsAsync(
        IReadOnlyCollection<long> fleetIds,
        CancellationToken cancellationToken = default) =>
        _battleReads.GetFleetsAsync(fleetIds, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<BattleShipDto>> GetBattleShipsAsync(
        IReadOnlyCollection<long> shipIds,
        CancellationToken cancellationToken = default) =>
        _battleReads.GetShipsAsync(shipIds, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<BattleFormationDto>> GetBattleFormationsAsync(
        long fleetId,
        CancellationToken cancellationToken = default) =>
        _battleFormations.ReadForBattleAsync(fleetId, cancellationToken);

    /// <inheritdoc />
    public Task<BattleHoldDto> GetBattleHoldAsync(long fleetId, CancellationToken cancellationToken = default) =>
        _battleReads.GetHoldAsync(fleetId, cancellationToken);

    /// <inheritdoc />
    public Task SaveBattleFormationAsync(
        long fleetId,
        long formationId,
        SaveBattleFormationInput input,
        CancellationToken cancellationToken = default) =>
        _battleFormations.SaveFromBattleAsync(fleetId, formationId, input, cancellationToken);
}
