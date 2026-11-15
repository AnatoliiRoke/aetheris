using Aetheris.Fleet.Data;
using Aetheris.Fleet.Data.Entities;
using Aetheris.World;
using Aetheris.World.Api;
using Microsoft.EntityFrameworkCore;

namespace Aetheris.Fleet.Services;

/// <summary>
/// Whether a player can see a fleet (task 00064).
/// </summary>
/// <remarks>
/// Radar does not return fleets. A fleet is visible when the whole map is open, when it stands
/// on an object the player sees, or when its point in the galaxy lies inside a radar circle or
/// an unexpired scan. Circle coordinates are local to their sector, so the sector origin is added
/// the same way the map does.
/// </remarks>
public sealed class FleetSightService
{
    private readonly FleetDbContext _dbContext;
    private readonly IWorldModule _world;

    /// <summary>
    /// Initializes a new instance of the <see cref="FleetSightService"/> class.
    /// </summary>
    /// <param name="dbContext">The fleet context.</param>
    /// <param name="world">The places of the sectors and what a player sees.</param>
    public FleetSightService(FleetDbContext dbContext, IWorldModule world)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(world);

        _dbContext = dbContext;
        _world = world;
    }

    /// <summary>
    /// Tells whether the player sees the fleet at a point of the galaxy.
    /// </summary>
    /// <param name="playerId">The player.</param>
    /// <param name="fleet">The fleet.</param>
    /// <param name="position">The point of the fleet in the galaxy.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns><see langword="true"/> when the fleet is visible. The player's own fleets are visible.</returns>
    public async Task<bool> SeesAsync(
        string playerId,
        FleetEntity fleet,
        MotionPoint position,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(playerId);
        ArgumentNullException.ThrowIfNull(fleet);

        if (string.Equals(fleet.PlayerId, playerId, StringComparison.Ordinal))
        {
            return true;
        }

        PlayerSight sight = await _world.GetPlayerSightAsync(playerId, cancellationToken).ConfigureAwait(false);

        if (sight.SeesEverything)
        {
            return true;
        }

        if (fleet.ObjectId is { } objectId && fleet.StateCode == FleetStates.Stationed && sight.SeesObject(objectId))
        {
            return true;
        }

        IReadOnlyList<SightCircle> circles = sight.Circles;

        if (circles.Count == 0)
        {
            return false;
        }

        int[] sectorIds = [.. circles.Select(circle => circle.SectorId).Distinct()];
        IReadOnlyDictionary<int, SectorPlaceDto> origins = await _world
            .GetSectorPlacesAsync(sectorIds, cancellationToken)
            .ConfigureAwait(false);

        return circles.Any(circle => Covers(position, origins, circle.SectorId, circle.X, circle.Y, circle.Z, circle.Radius));
    }

    /// <summary>
    /// Reads the foreign fleets the player can see, with the point each one is at.
    /// </summary>
    /// <param name="playerId">The player.</param>
    /// <param name="now">The moment the points are counted at.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The visible foreign fleets. The player's own fleets are not included.</returns>
    public async Task<IReadOnlyList<SightedFleet>> ReadForeignAsync(
        string playerId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(playerId);

        PlayerSight sight = await _world.GetPlayerSightAsync(playerId, cancellationToken).ConfigureAwait(false);
        List<FleetEntity> candidates = await LoadCandidatesAsync(playerId, sight, cancellationToken).ConfigureAwait(false);

        if (candidates.Count == 0)
        {
            return [];
        }

        long[] fleetIds = [.. candidates.Select(fleet => fleet.Id)];
        Dictionary<long, FleetFlightEntity> flights = await _dbContext.FleetFlights.AsNoTracking()
            .Where(flight => fleetIds.Contains(flight.FleetId))
            .ToDictionaryAsync(flight => flight.FleetId, cancellationToken)
            .ConfigureAwait(false);

        long[] planetIds =
        [
            .. candidates
                .Where(fleet => !flights.ContainsKey(fleet.Id) && fleet.PositionX is null && fleet.PlanetId > 0)
                .Select(fleet => fleet.PlanetId)
                .Distinct(),
        ];
        IReadOnlyDictionary<long, WorldPlaceDto> planets = planetIds.Length == 0
            ? new Dictionary<long, WorldPlaceDto>()
            : await _world.GetPlanetPlacesAsync(planetIds, cancellationToken).ConfigureAwait(false);

        IReadOnlyList<SightCircle> circles = sight.Circles;
        int[] sectorIds = [.. circles.Select(circle => circle.SectorId).Distinct()];
        IReadOnlyDictionary<int, SectorPlaceDto> origins = sectorIds.Length == 0 || sight.SeesEverything
            ? new Dictionary<int, SectorPlaceDto>()
            : await _world.GetSectorPlacesAsync(sectorIds, cancellationToken).ConfigureAwait(false);

        List<SightedFleet> sighted = [];

        foreach (FleetEntity fleet in candidates)
        {
            flights.TryGetValue(fleet.Id, out FleetFlightEntity? flight);
            MotionPoint? point = PointOf(fleet, flight, planets, now);

            if (point is not { } place)
            {
                continue;
            }

            bool openObject = fleet.ObjectId is { } objectId
                && fleet.StateCode == FleetStates.Stationed
                && sight.SeesObject(objectId);

            if (!sight.SeesEverything && !openObject && !Covered(place, circles, origins))
            {
                continue;
            }

            sighted.Add(new SightedFleet(fleet, flight, place));
        }

        return sighted;
    }

    private async Task<List<FleetEntity>> LoadCandidatesAsync(
        string playerId,
        PlayerSight sight,
        CancellationToken cancellationToken)
    {
        if (sight.SeesEverything)
        {
            return await _dbContext.Fleets.AsNoTracking()
                .Where(fleet => fleet.PlayerId != playerId)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        long[] objectIds = [.. sight.VisibleObjectIds];
        int[] sectorIds = [.. sight.Circles.Select(circle => circle.SectorId).Distinct()];
        HashSet<long> ids = [];

        if (objectIds.Length > 0)
        {
            List<long> standing = await _dbContext.Fleets.AsNoTracking()
                .Where(fleet => fleet.PlayerId != playerId
                    && fleet.StateCode == FleetStates.Stationed
                    && fleet.ObjectId != null
                    && objectIds.Contains(fleet.ObjectId.Value))
                .Select(fleet => fleet.Id)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            foreach (long standingId in standing)
            {
                ids.Add(standingId);
            }
        }

        if (sectorIds.Length > 0)
        {
            List<long> inSector = await _dbContext.Fleets.AsNoTracking()
                .Where(fleet => fleet.PlayerId != playerId && sectorIds.Contains(fleet.SectorId))
                .Select(fleet => fleet.Id)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            List<long> onRoute = await (
                    from flight in _dbContext.FleetFlights.AsNoTracking()
                    join fleet in _dbContext.Fleets.AsNoTracking() on flight.FleetId equals fleet.Id
                    where fleet.PlayerId != playerId
                        && (sectorIds.Contains(flight.FromSectorId) || sectorIds.Contains(flight.ToSectorId))
                    select fleet.Id)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            foreach (long sectorFleetId in inSector)
            {
                ids.Add(sectorFleetId);
            }

            foreach (long routeFleetId in onRoute)
            {
                ids.Add(routeFleetId);
            }
        }

        if (ids.Count == 0)
        {
            return [];
        }

        long[] wanted = [.. ids];

        return await _dbContext.Fleets.AsNoTracking()
            .Where(fleet => wanted.Contains(fleet.Id))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    private static MotionPoint? PointOf(
        FleetEntity fleet,
        FleetFlightEntity? flight,
        IReadOnlyDictionary<long, WorldPlaceDto> planets,
        DateTimeOffset now)
    {
        if (flight is not null)
        {
            return FleetMotions.FromFlight(flight).At(now);
        }

        if (fleet.PositionX is { } x && fleet.PositionY is { } y && fleet.PositionZ is { } z)
        {
            return new MotionPoint(x, y, z);
        }

        if (fleet.PlanetId > 0 && planets.TryGetValue(fleet.PlanetId, out WorldPlaceDto? planet))
        {
            return new MotionPoint(planet.X, planet.Y, planet.Z);
        }

        return null;
    }

    private static bool Covered(
        MotionPoint position,
        IReadOnlyList<SightCircle> circles,
        IReadOnlyDictionary<int, SectorPlaceDto> origins) =>
        circles.Any(circle => Covers(position, origins, circle.SectorId, circle.X, circle.Y, circle.Z, circle.Radius));

    private static bool Covers(
        MotionPoint position,
        IReadOnlyDictionary<int, SectorPlaceDto> origins,
        int sectorId,
        double localX,
        double localY,
        double localZ,
        double radius)
    {
        if (!origins.TryGetValue(sectorId, out SectorPlaceDto? origin))
        {
            return false;
        }

        double dx = position.X - origin.X - localX;
        double dy = position.Y - origin.Y - localY;
        double dz = position.Z - origin.Z - localZ;

        return (dx * dx) + (dy * dy) + (dz * dz) <= radius * radius;
    }
}

/// <summary>
/// A foreign fleet the player can see, and where it is (task 00064).
/// </summary>
/// <param name="Fleet">The fleet.</param>
/// <param name="Flight">The flight, or <see langword="null"/> when the fleet stands.</param>
/// <param name="Point">The point of the fleet in the galaxy.</param>
public sealed record SightedFleet(FleetEntity Fleet, FleetFlightEntity? Flight, MotionPoint Point);
