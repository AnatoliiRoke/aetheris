using Aetheris.Core.Configuration;
using Aetheris.World.Api;
using Aetheris.World.Configuration;
using Aetheris.World.Data.Entities;
using Aetheris.World.Extraction;
using Aetheris.World.Services;

namespace Aetheris.World;

/// <summary>
/// The implementation of <see cref="IWorldModule"/>: a thin front of the world services.
/// </summary>
public sealed class WorldModule : IWorldModule
{
    private readonly WorldGenerationService _generation;
    private readonly StartPlanetAllocator _allocator;
    private readonly CivilizationService _civilizations;
    private readonly FieldService _fields;
    private readonly NebulaExtractionService _nebulae;
    private readonly WorldQueryService _queries;
    private readonly WorldPlaceService _places;
    private readonly PlanetClaimService _claims;
    private readonly GenerationRunService _runs;
    private readonly DepositRichnessService _deposits;
    private readonly IGameConfig _config;
    private readonly ScanSnapshotService _snapshots;

    /// <summary>
    /// Initializes a new instance of the <see cref="WorldModule"/> class.
    /// </summary>
    /// <param name="generation">The generation service.</param>
    /// <param name="allocator">The start body allocator.</param>
    /// <param name="civilizations">The civilization service.</param>
    /// <param name="fields">The field service.</param>
    /// <param name="queries">The read service.</param>
    /// <param name="places">The places of the map for the flights.</param>
    /// <param name="runs">The generation runs of the admin panel.</param>
    /// <param name="config">The game configuration.</param>
    public WorldModule(
        WorldGenerationService generation,
        StartPlanetAllocator allocator,
        CivilizationService civilizations,
        FieldService fields,
        NebulaExtractionService nebulae,
        WorldQueryService queries,
        WorldPlaceService places,
        PlanetClaimService claims,
        GenerationRunService runs,
        DepositRichnessService deposits,
        IGameConfig config,
        ScanSnapshotService snapshots)
    {
        ArgumentNullException.ThrowIfNull(generation);
        ArgumentNullException.ThrowIfNull(allocator);
        ArgumentNullException.ThrowIfNull(civilizations);
        ArgumentNullException.ThrowIfNull(fields);
        ArgumentNullException.ThrowIfNull(nebulae);
        ArgumentNullException.ThrowIfNull(queries);
        ArgumentNullException.ThrowIfNull(places);
        ArgumentNullException.ThrowIfNull(claims);
        ArgumentNullException.ThrowIfNull(runs);
        ArgumentNullException.ThrowIfNull(deposits);
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(snapshots);

        _generation = generation;
        _allocator = allocator;
        _civilizations = civilizations;
        _fields = fields;
        _nebulae = nebulae;
        _queries = queries;
        _places = places;
        _claims = claims;
        _runs = runs;
        _deposits = deposits;
        _config = config;
        _snapshots = snapshots;
    }

    /// <inheritdoc />
    public string ModuleName => "World";

    /// <inheritdoc />
    public Task<ScanSnapshotResult> TakeScanSnapshotAsync(string playerId, int sectorId, double x, double y, double z, double radius, DateTimeOffset now, DateTimeOffset expiresAt, CancellationToken cancellationToken = default) =>
        _snapshots.TakeAsync(playerId, sectorId, x, y, z, radius, now, expiresAt, cancellationToken);

    /// <inheritdoc />
    public TimeSpan InSystemTravelTime => WorldSettings.From(_config).InSystemTravelTime;

    /// <inheritdoc />
    public Task<WorldBootstrapResult> EnsureWorldAsync(CancellationToken cancellationToken = default) =>
        _generation.EnsureWorldAsync(cancellationToken);

    /// <inheritdoc />
    public Task<SectorSummary> AddSectorAsync(long? seed, bool isNewbie, string actorId, CancellationToken cancellationToken = default) =>
        _generation.AddSectorAsync(seed, isNewbie, actorId, cancellationToken);

    /// <inheritdoc />
    public Task<int> FailInterruptedGenerationRunsAsync(CancellationToken cancellationToken = default) =>
        _runs.FailInterruptedAsync(cancellationToken);

    /// <inheritdoc />
    public Task<SectorSummary> RegenerateSectorAsync(int sectorId, long? seed, string actorId, CancellationToken cancellationToken = default) =>
        _generation.RegenerateSectorAsync(sectorId, seed, actorId, cancellationToken);

    /// <inheritdoc />
    public Task<SectorStatistics?> GetSectorStatisticsAsync(int sectorId, CancellationToken cancellationToken = default) =>
        _generation.GetStatisticsAsync(sectorId, cancellationToken);

    /// <inheritdoc />
    public Task<StartPlanetResult> AllocateStartPlanetAsync(string playerId, CancellationToken cancellationToken = default) =>
        _allocator.AllocateAsync(playerId, null, cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<RaceDto>> GetRacesAsync(CancellationToken cancellationToken = default) =>
        await _civilizations.GetRacesAsync(cancellationToken).ConfigureAwait(false);

    /// <inheritdoc />
    public Task<CivilizationSummary?> GetCivilizationAsync(string playerId, CancellationToken cancellationToken = default) =>
        _civilizations.GetAsync(playerId, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyDictionary<string, PlayerRaceBrief>> GetRaceBriefsAsync(IReadOnlyCollection<string> playerIds, CancellationToken cancellationToken = default) =>
        _civilizations.GetRaceBriefsAsync(playerIds, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyDictionary<long, double>> GetPlanetDistancesAsync(long fromPlanetId, IReadOnlyCollection<long> planetIds, CancellationToken cancellationToken = default) =>
        _queries.GetPlanetDistancesAsync(fromPlanetId, planetIds, cancellationToken);

    /// <inheritdoc />
    public Task ReleasePlayerAsync(string playerId, CancellationToken cancellationToken = default) =>
        _civilizations.ReleaseAsync(playerId, cancellationToken);

    /// <inheritdoc />
    public Task<ExtractionResult> ExtractFromFieldAsync(long fieldId, long processingMass, long freeHold, CancellationToken cancellationToken = default) =>
        _fields.ExtractAsync(fieldId, processingMass, freeHold, cancellationToken);

    /// <inheritdoc />
    public Task<ExtractionResult> ExtractFromNebulaAsync(long nebulaId, long processingMass, long freeHold, CancellationToken cancellationToken = default) =>
        _nebulae.ExtractAsync(nebulaId, processingMass, freeHold, cancellationToken);

    /// <inheritdoc />
    public Task<double?> GetSystemDistanceAsync(long fromSystemId, long toSystemId, CancellationToken cancellationToken = default) =>
        _queries.GetSystemDistanceAsync(fromSystemId, toSystemId, cancellationToken);

    /// <inheritdoc />
    public Task<SystemContentDto?> GetSystemContentAsync(long systemId, CancellationToken cancellationToken = default) =>
        _queries.GetSystemContentAsync(null, systemId, cancellationToken);

    /// <inheritdoc />
    public Task<PlaceContentDto?> GetPlaceContentAsync(long objectId, CancellationToken cancellationToken = default) =>
        _queries.GetPlaceContentAsync(objectId, cancellationToken);

    /// <inheritdoc />
    public Task<WorldPlaceDto?> GetObjectPlaceAsync(long objectId, CancellationToken cancellationToken = default) =>
        _places.GetObjectPlaceAsync(objectId, cancellationToken);

    /// <inheritdoc />
    public Task<WorldPlaceDto?> GetSystemEdgePlaceAsync(long systemId, CancellationToken cancellationToken = default) =>
        _places.GetSystemEdgePlaceAsync(systemId, cancellationToken);

    /// <inheritdoc />
    public Task<WorldPlaceDto?> GetPlanetPlaceAsync(long planetId, CancellationToken cancellationToken = default) =>
        _places.GetPlanetPlaceAsync(planetId, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyDictionary<int, SectorPlaceDto>> GetSectorPlacesAsync(
        IReadOnlyCollection<int> sectorIds,
        CancellationToken cancellationToken = default) =>
        _queries.GetSectorPlacesAsync(sectorIds, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyDictionary<long, WorldPlaceDto>> GetPlanetPlacesAsync(
        IReadOnlyCollection<long> planetIds,
        CancellationToken cancellationToken = default) =>
        _queries.GetPlanetPlacesAsync(planetIds, cancellationToken);

    /// <inheritdoc />
    public Task<WorldPlaceDto?> GetPointPlaceAsync(int sectorId, double x, double y, double z, CancellationToken cancellationToken = default) =>
        _places.GetPointPlaceAsync(sectorId, x, y, z, cancellationToken);

    /// <inheritdoc />
    public Task<WorldPlaceDto?> FindExtractionPlaceAsync(double x, double y, double z, double tolerance, CancellationToken cancellationToken = default) =>
        _places.FindExtractionPlaceAsync(x, y, z, tolerance, cancellationToken);

    /// <inheritdoc />
    public double GetTravelDistance(WorldPlaceDto from, WorldPlaceDto to) =>
        _places.GetTravelDistance(from, to);

    /// <inheritdoc />
    public Task<PlanetFacts?> GetPlanetFactsAsync(long planetId, CancellationToken cancellationToken = default) =>
        _queries.GetPlanetFactsAsync(planetId, cancellationToken);

    /// <inheritdoc />
    public Task<string?> GetObjectTypeCodeAsync(int objectTypeId, CancellationToken cancellationToken = default) =>
        _queries.GetObjectTypeCodeAsync(objectTypeId, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<OwnedPlanet>> GetOwnedPlanetsAsync(string playerId, CancellationToken cancellationToken = default) =>
        _queries.GetOwnedPlanetsAsync(playerId, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyDictionary<string, int>> CountOwnedPlanetsAsync(IReadOnlyCollection<string> playerIds, CancellationToken cancellationToken = default) =>
        _queries.CountOwnedPlanetsAsync(playerIds, cancellationToken);

    /// <inheritdoc />
    public Task<ResourceCatalog> GetResourceCatalogAsync(CancellationToken cancellationToken = default) =>
        _queries.GetResourceCatalogAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<CivilizationHome>> GetCivilizationHomesAsync(CancellationToken cancellationToken = default) =>
        await _civilizations.GetHomesAsync(cancellationToken).ConfigureAwait(false);

    /// <inheritdoc />
    public Task<IReadOnlyDictionary<int, long>> TakeLegacyStorageAsync(long planetId, CancellationToken cancellationToken = default) =>
        _civilizations.TakeLegacyStorageAsync(planetId, cancellationToken);

    /// <inheritdoc />
    public Task<TerraformResult> TerraformAsync(
        long planetId,
        decimal multiplierMin,
        decimal multiplierMax,
        string actorId,
        string reason,
        CancellationToken cancellationToken = default) =>
        _deposits.TerraformAsync(planetId, multiplierMin, multiplierMax, actorId, reason, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<FreePlanetDto>> GetFreePlanetsByIdsAsync(IReadOnlyCollection<long> planetIds, CancellationToken cancellationToken = default) =>
        _queries.GetFreePlanetsByIdsAsync(planetIds, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<FreePlanetDto>> GetFreePlanetsAsync(string playerId, int sectorId, CancellationToken cancellationToken = default) =>
        _queries.GetFreePlanetsAsync(playerId, sectorId, null, cancellationToken);

    /// <inheritdoc />
    public async Task<PlanetClaimResult> ClaimPlanetAsync(long planetId, string playerId, int raceId, CancellationToken cancellationToken = default)
    {
        PlanetEntity planet = await _claims.ClaimAsync(planetId, playerId, raceId, cancellationToken).ConfigureAwait(false);

        return new PlanetClaimResult(planet.Id, planet.CelestialObjectId, planet.SectorId);
    }

    /// <inheritdoc />
    public Task<bool> PlanetSuitsRaceAsync(long planetId, int raceId, CancellationToken cancellationToken = default) =>
        _claims.SuitsRaceAsync(planetId, raceId, cancellationToken);

    /// <inheritdoc />
    public Task<int> AssignStartBuildingAsync(int buildingTypeId, int level, CancellationToken cancellationToken = default) =>
        _civilizations.AssignStartBuildingAsync(buildingTypeId, level, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<WorldBodyInRangeDto>> GetBodiesAndFieldsAsync(
        int sectorId,
        double centerX,
        double centerY,
        double centerZ,
        double radius,
        CancellationToken cancellationToken = default) =>
        _queries.GetBodiesAndFieldsAsync(sectorId, centerX, centerY, centerZ, radius, cancellationToken);

    /// <inheritdoc />
    public Task<PlayerSight> GetPlayerSightAsync(string playerId, CancellationToken cancellationToken = default) =>
        _queries.GetPlayerSightAsync(playerId, cancellationToken);
}
