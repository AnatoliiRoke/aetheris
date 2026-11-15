using Aetheris.World.Api;
using Aetheris.World.Extraction;

namespace Aetheris.World;

/// <summary>
/// The public contract of the World module (task 00004).
/// </summary>
/// <remarks>
/// The module owns the galaxy, its sectors, star systems, bodies, fields and nebulae, and
/// the rules of their existence. Other modules reach the world only through this interface,
/// never through its tables (documentation/tech/01, section 8).
/// </remarks>
public interface IWorldModule
{
    /// <summary>
    /// Gets the module name, used in logs and diagnostics.
    /// </summary>
    string ModuleName { get; }

    /// <summary>Captures the world within the given absolute sphere for a player.</summary>
    /// <param name="playerId">The player.</param>
    /// <param name="sectorId">The sector containing the centre.</param>
    /// <param name="x">The absolute x coordinate.</param>
    /// <param name="y">The absolute y coordinate.</param>
    /// <param name="z">The absolute z coordinate.</param>
    /// <param name="radius">The radius.</param>
    /// <param name="now">The scan time.</param>
    /// <param name="expiresAt">The expiration time.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The recorded scan and its report data.</returns>
    Task<ScanSnapshotResult> TakeScanSnapshotAsync(string playerId, int sectorId, double x, double y, double z, double radius, DateTimeOffset now, DateTimeOffset expiresAt, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the fixed travel time inside a star system (task 00004, decision 3).
    /// </summary>
    TimeSpan InSystemTravelTime { get; }

    /// <summary>
    /// Creates the galaxy and the initial sectors when they are missing; a repeated call
    /// changes nothing.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>What was created.</returns>
    Task<WorldBootstrapResult> EnsureWorldAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Adds a sector at the edge of the galaxy.
    /// </summary>
    /// <param name="seed">The seed, or <see langword="null"/> to derive it.</param>
    /// <param name="isNewbie">Whether newcomers start there.</param>
    /// <param name="actorId">Who adds the sector.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The new sector.</returns>
    Task<SectorSummary> AddSectorAsync(long? seed, bool isNewbie, string actorId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Marks the generation runs that were running when the server stopped as failed, so a new
    /// run can start (task 00007, decision 3).
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The number of runs marked.</returns>
    Task<int> FailInterruptedGenerationRunsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Generates a sector without owners again.
    /// </summary>
    /// <param name="sectorId">The sector.</param>
    /// <param name="seed">The new seed, or <see langword="null"/> to keep the old one.</param>
    /// <param name="actorId">Who starts the action.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The sector.</returns>
    Task<SectorSummary> RegenerateSectorAsync(int sectorId, long? seed, string actorId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Counts the content of a sector.
    /// </summary>
    /// <param name="sectorId">The sector.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The statistics, or <see langword="null"/> when the sector does not exist.</returns>
    Task<SectorStatistics?> GetSectorStatisticsAsync(int sectorId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gives a player a free start body, atomically and once.
    /// </summary>
    /// <param name="playerId">The player.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The start body.</returns>
    Task<StartPlanetResult> AllocateStartPlanetAsync(string playerId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the races of the world with their identifiers and their codes (task 00013).
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The races.</returns>
    Task<IReadOnlyList<RaceDto>> GetRacesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the civilization of a player: the race and the home body chosen at the first step
    /// of the game (task 00006, decision 9).
    /// </summary>
    /// <param name="playerId">The player.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The civilization, or <see langword="null"/> when the player has not created one yet.</returns>
    Task<CivilizationSummary?> GetCivilizationAsync(string playerId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Releases everything a player holds in the world, when the account is deleted: the
    /// bodies become free again.
    /// </summary>
    /// <param name="playerId">The player.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A task that completes when the player is released.</returns>
    Task ReleasePlayerAsync(string playerId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the races of several players in one read, for the modules that show a player to other
    /// players (task 00024: the seller of a lot).
    /// </summary>
    /// <param name="playerIds">The players.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The race by player; a player without a civilization is not in the answer.</returns>
    Task<IReadOnlyDictionary<string, PlayerRaceBrief>> GetRaceBriefsAsync(IReadOnlyCollection<string> playerIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the distances from one body to other bodies in one read, zero inside one system.
    /// </summary>
    /// <param name="fromPlanetId">The body the distances are counted from.</param>
    /// <param name="planetIds">The other bodies.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The distance by body; a body that is unknown is not in the answer.</returns>
    Task<IReadOnlyDictionary<long, double>> GetPlanetDistancesAsync(long fromPlanetId, IReadOnlyCollection<long> planetIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// Processes one cycle on an asteroid field.
    /// </summary>
    /// <param name="fieldId">The field.</param>
    /// <param name="processingMass">The mass the module processes per cycle.</param>
    /// <param name="freeHold">The free room of the hold.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The yield.</returns>
    Task<ExtractionResult> ExtractFromFieldAsync(long fieldId, long processingMass, long freeHold, CancellationToken cancellationToken = default);

    /// <summary>
    /// Processes one cycle on a nebula.
    /// </summary>
    /// <param name="nebulaId">The nebula.</param>
    /// <param name="processingMass">The mass the module processes per cycle.</param>
    /// <param name="freeHold">The free room of the hold.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The yield.</returns>
    Task<ExtractionResult> ExtractFromNebulaAsync(long nebulaId, long processingMass, long freeHold, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the distance between two star systems.
    /// </summary>
    /// <param name="fromSystemId">The first system.</param>
    /// <param name="toSystemId">The second system.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The three-dimensional distance, or <see langword="null"/> when a system is unknown.</returns>
    Task<double?> GetSystemDistanceAsync(long fromSystemId, long toSystemId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the content of a star system without the visibility filter, for the server itself.
    /// </summary>
    /// <param name="systemId">The system.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The content, or <see langword="null"/>.</returns>
    Task<SystemContentDto?> GetSystemContentAsync(long systemId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the place of the map by its identifier, without the visibility filter, for the server
    /// itself: a field of a sector, a field of a system, a gas giant or a nebula (task 00050).
    /// </summary>
    /// <param name="objectId">The object of the map.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The place, or <see langword="null"/> when the object is unknown.</returns>
    Task<PlaceContentDto?> GetPlaceContentAsync(long objectId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the place of an object of the map in the coordinates of the galaxy, without the
    /// visibility filter, for the server itself (task 00053).
    /// </summary>
    /// <param name="objectId">The object of the map.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The place, or <see langword="null"/> when the object is unknown or a depleted field.</returns>
    Task<WorldPlaceDto?> GetObjectPlaceAsync(long objectId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the place of the edge of a star system (task 00072): the last orbit of the system, as
    /// the data of the world give it, with the coordinates of the system.
    /// </summary>
    /// <param name="systemId">The system.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The place, or <see langword="null"/> when the system is unknown or has no object.</returns>
    Task<WorldPlaceDto?> GetSystemEdgePlaceAsync(long systemId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the place of a body in the coordinates of the galaxy (task 00053).
    /// </summary>
    /// <param name="planetId">The body.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The place, or <see langword="null"/> when the body is unknown.</returns>
    Task<WorldPlaceDto?> GetPlanetPlaceAsync(long planetId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the places of bodies in the coordinates of the galaxy (task 00059).
    /// </summary>
    /// <remarks>
    /// The bodies are read in one query, so a map that shows the fleets of the player reads the
    /// world once and not once for every body the fleets stand on.
    /// </remarks>
    /// <param name="planetIds">The bodies.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The place of every body that exists, by its identifier.</returns>
    Task<IReadOnlyDictionary<long, WorldPlaceDto>> GetPlanetPlacesAsync(
        IReadOnlyCollection<long> planetIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the places of sectors in the coordinates of the galaxy (task 00059).
    /// </summary>
    /// <remarks>
    /// The sectors are read in one query, so a map that shows the route of a fleet reads the world
    /// once and not once for every sector of the route.
    /// </remarks>
    /// <param name="sectorIds">The sectors.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The place of every sector that exists, by its identifier.</returns>
    Task<IReadOnlyDictionary<int, SectorPlaceDto>> GetSectorPlacesAsync(
        IReadOnlyCollection<int> sectorIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a point of open space inside a sector as a place (task 00053).
    /// </summary>
    /// <param name="sectorId">The sector.</param>
    /// <param name="x">The first axis inside the sector.</param>
    /// <param name="y">The second axis inside the sector.</param>
    /// <param name="z">The third axis inside the sector.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The place, or <see langword="null"/> when the sector is unknown or the point lies outside it.</returns>
    Task<WorldPlaceDto?> GetPointPlaceAsync(int sectorId, double x, double y, double z, CancellationToken cancellationToken = default);

    /// <summary>
    /// Finds the place a fleet standing at a point of the galaxy takes from (task 00054): the nearest of
    /// the free asteroid fields whose point is within the tolerance of the point and the nebulae whose
    /// sphere holds the point. A gas giant and a field of a star system are not found by the point: a
    /// fleet stands at them by the reference to their object.
    /// </summary>
    /// <param name="x">The first axis in the galaxy.</param>
    /// <param name="y">The second axis in the galaxy.</param>
    /// <param name="z">The third axis in the galaxy.</param>
    /// <param name="tolerance">How far from the point of a free field the point may lie, in the units of the map.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The place, or <see langword="null"/> when the point holds nothing to take from.</returns>
    Task<WorldPlaceDto?> FindExtractionPlaceAsync(double x, double y, double z, double tolerance, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the distance a fleet flies between two places (task 00053): inside a star system it is
    /// the number of orbits between the places times the step of an orbit, elsewhere it is the
    /// three-dimensional distance between the coordinates of the galaxy.
    /// </summary>
    /// <param name="from">The place the flight starts at.</param>
    /// <param name="to">The place the flight ends at.</param>
    /// <returns>The distance, in the units of the map.</returns>
    double GetTravelDistance(WorldPlaceDto from, WorldPlaceDto to);

    /// <summary>
    /// Gets the facts of a body for another module: the sector, the owner and the deposits.
    /// </summary>
    /// <param name="planetId">The body.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The facts, or <see langword="null"/> when the body does not exist.</returns>
    Task<PlanetFacts?> GetPlanetFactsAsync(long planetId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the neutral code of a type of an object, so another module can name a body by its
    /// type (task 00020).
    /// </summary>
    /// <param name="objectTypeId">The type.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The code of the type, or <see langword="null"/> when the type is unknown.</returns>
    Task<string?> GetObjectTypeCodeAsync(int objectTypeId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the bodies a player owns: the home body and the colonies.
    /// </summary>
    /// <param name="playerId">The player.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The bodies in the order of their identifiers.</returns>
    Task<IReadOnlyList<OwnedPlanet>> GetOwnedPlanetsAsync(string playerId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Counts the bodies of several players in one read.
    /// </summary>
    /// <param name="playerIds">The players.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The number of bodies by player. A player with none is absent.</returns>
    Task<IReadOnlyDictionary<string, int>> CountOwnedPlanetsAsync(IReadOnlyCollection<string> playerIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the resource types and their groups.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The catalog.</returns>
    Task<ResourceCatalog> GetResourceCatalogAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the home body of every civilization with the start building of its race, so the
    /// module of the bodies can adopt the civilizations created before it.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The home bodies.</returns>
    Task<IReadOnlyList<CivilizationHome>> GetCivilizationHomesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Takes the amounts of a body out of the storage of task 00006; a second call returns nothing.
    /// </summary>
    /// <param name="planetId">The body.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The amounts by resource.</returns>
    Task<IReadOnlyDictionary<int, long>> TakeLegacyStorageAsync(long planetId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Terraforms a free body that may be settled: rolls a multiplier in the range for every
    /// deposit, separately, raises the deposits that are poorer than their roll, marks the body
    /// as terraformed and writes the change in the journal of the world (task 00014, sections 9
    /// and 11). A colony, a body that may not be colonized and a body terraformed before are
    /// refused and change nothing; the body stays free and gets no owner.
    /// </summary>
    /// <param name="planetId">The body.</param>
    /// <param name="multiplierMin">The lowest multiplier of the roll.</param>
    /// <param name="multiplierMax">The highest multiplier of the roll.</param>
    /// <param name="actorId">Who terraformed the body.</param>
    /// <param name="reason">Why the deposits changed.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The outcome and the deposits that changed.</returns>
    Task<TerraformResult> TerraformAsync(
        long planetId,
        decimal multiplierMin,
        decimal multiplierMax,
        string actorId,
        string reason,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the bodies among the given ones that are free and may be colonized, whatever sector
    /// they are in. The caller says which bodies it may show: a ship that stands by a body sees it.
    /// </summary>
    /// <param name="planetIds">The bodies.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The free bodies that may be colonized, in the order of their identifiers.</returns>
    Task<IReadOnlyList<FreePlanetDto>> GetFreePlanetsByIdsAsync(IReadOnlyCollection<long> planetIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the free bodies of a sector that a player sees and may colonize, at most one page.
    /// </summary>
    /// <param name="playerId">The player.</param>
    /// <param name="sectorId">The sector.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The free bodies.</returns>
    Task<IReadOnlyList<FreePlanetDto>> GetFreePlanetsAsync(string playerId, int sectorId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Claims a free body for a player (task 00073): the body must be free, colonizable and of a
    /// type that suits the race of the player. The row of the body is locked, so two fleets that fly
    /// to the same body cannot take it twice.
    /// </summary>
    /// <param name="planetId">The body.</param>
    /// <param name="playerId">The owner of the body.</param>
    /// <param name="raceId">The race of the player.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The body, as it is now.</returns>
    Task<PlanetClaimResult> ClaimPlanetAsync(long planetId, string playerId, int raceId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Checks that a body suits the race of a player, without taking it (task 00073).
    /// </summary>
    /// <param name="planetId">The body.</param>
    /// <param name="raceId">The race of the player.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>Whether the body suits the race.</returns>
    Task<bool> PlanetSuitsRaceAsync(long planetId, int raceId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sets the start building of every race that has none yet (task 00011).
    /// </summary>
    /// <param name="buildingTypeId">The building type.</param>
    /// <param name="level">The level.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The number of races changed.</returns>
    Task<int> AssignStartBuildingAsync(int buildingTypeId, int level, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the planets and the asteroid fields of a sector that lie within a radius of a point
    /// (task 00064). Gas giants are not included. A depleted field is not included.
    /// </summary>
    /// <param name="sectorId">The sector.</param>
    /// <param name="centerX">The first axis of the point in the galaxy.</param>
    /// <param name="centerY">The second axis of the point in the galaxy.</param>
    /// <param name="centerZ">The third axis of the point in the galaxy.</param>
    /// <param name="radius">The radius, in the units of the galaxy.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The bodies. The read is one query; the radius is applied after it.</returns>
    Task<IReadOnlyList<WorldBodyInRangeDto>> GetBodiesAndFieldsAsync(
        int sectorId,
        double centerX,
        double centerY,
        double centerZ,
        double radius,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets what a player sees of the map, so another module can tell whether a fleet is visible
    /// (task 00064). Radar circles and unexpired scans are one list of circles in sector coordinates.
    /// </summary>
    /// <param name="playerId">The player.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The open part of the map. The read is the one visibility read the map already uses.</returns>
    Task<PlayerSight> GetPlayerSightAsync(string playerId, CancellationToken cancellationToken = default);
}
