using Aetheris.Fleet.Api;
using Aetheris.Fleet.Data;
using Aetheris.Fleet.Data.Entities;
using Aetheris.Production;
using Aetheris.Production.Api;
using Microsoft.EntityFrameworkCore;

namespace Aetheris.Fleet.Services;

/// <summary>
/// How far a fleet can see another fleet (task 00064).
/// </summary>
/// <remarks>
/// The range is the greatest detection of the modules of the fleet that holds the stance,
/// multiplied by the greatest hull signature of the fleet it looks at. A missing detection or a
/// signature of zero sees nothing. <see cref="ShipModuleDto.SignatureCut"/> is a share of one hull
/// and is not applied to the fleet here.
/// </remarks>
public sealed class DetectionRangeService
{
    private readonly FleetDbContext _dbContext;
    private readonly IProductionModule _production;

    /// <summary>
    /// Initializes a new instance of the <see cref="DetectionRangeService"/> class.
    /// </summary>
    /// <param name="dbContext">The fleet context.</param>
    /// <param name="production">The catalog of the ships.</param>
    public DetectionRangeService(FleetDbContext dbContext, IProductionModule production)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(production);

        _dbContext = dbContext;
        _production = production;
    }

    /// <summary>
    /// The detection and the signature of one fleet.
    /// </summary>
    /// <param name="Detection">The greatest detection of its modules.</param>
    /// <param name="Signature">The greatest hull signature of its ships.</param>
    public readonly record struct FleetSensor(double Detection, double Signature);

    /// <summary>
    /// Reads the sensors of several fleets in one query and one catalog read.
    /// </summary>
    /// <param name="fleetIds">The fleets.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The sensor of every fleet that was asked for. A fleet with no modules has zeros.</returns>
    public async Task<IReadOnlyDictionary<long, FleetSensor>> ReadAsync(
        IReadOnlyCollection<long> fleetIds,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(fleetIds);

        Dictionary<long, FleetSensor> sensors = [];

        foreach (long fleetId in fleetIds.Distinct())
        {
            sensors[fleetId] = new FleetSensor(0d, 0d);
        }

        if (sensors.Count == 0)
        {
            return sensors;
        }

        long[] ids = [.. sensors.Keys];
        var fitted = await (
                from module in _dbContext.ShipModules.AsNoTracking()
                join ship in _dbContext.FleetShips.AsNoTracking() on module.ShipId equals ship.ShipId
                where ids.Contains(ship.FleetId)
                    && module.Quantity > 0
                    && module.ConditionCode != ShipModuleConditions.Destroyed
                select new FittedPart(ship.FleetId, module.IsHull, module.PartTypeId))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (fitted.Count == 0)
        {
            return sensors;
        }

        ShipCatalogDto catalog = await _production.GetShipCatalogAsync(cancellationToken).ConfigureAwait(false);
        Dictionary<int, ShipModuleDto> modules = catalog.Modules.ToDictionary(module => module.Id);
        Dictionary<int, ShipHullDto> hulls = catalog.Hulls.ToDictionary(hull => hull.Id);

        foreach (IGrouping<long, FittedPart> group in fitted.GroupBy(part => part.FleetId))
        {
            double detection = 0d;
            double signature = 0d;

            foreach (FittedPart part in group)
            {
                if (part.IsHull && hulls.TryGetValue(part.PartTypeId, out ShipHullDto? hull))
                {
                    signature = Math.Max(signature, (double)hull.Signature);
                }

                if (modules.TryGetValue(part.PartTypeId, out ShipModuleDto? module))
                {
                    decimal amount = module.Facts?
                        .Where(fact => fact.Kind == CharacteristicKinds.Detection)
                        .Select(fact => fact.Amount)
                        .DefaultIfEmpty(0m)
                        .Max() ?? 0m;

                    detection = Math.Max(detection, (double)amount);
                }
            }

            sensors[group.Key] = new FleetSensor(detection, signature);
        }

        return sensors;
    }

    /// <summary>
    /// The range at which one fleet sees another.
    /// </summary>
    /// <param name="sensors">The sensors.</param>
    /// <param name="observerFleetId">The fleet that holds the stance.</param>
    /// <param name="targetFleetId">The fleet that is looked at.</param>
    /// <returns>The range in world units. Zero when either side has nothing to measure.</returns>
    public static double Range(IReadOnlyDictionary<long, FleetSensor> sensors, long observerFleetId, long targetFleetId)
    {
        ArgumentNullException.ThrowIfNull(sensors);

        sensors.TryGetValue(observerFleetId, out FleetSensor observer);
        sensors.TryGetValue(targetFleetId, out FleetSensor target);

        return observer.Detection * target.Signature;
    }

    private readonly record struct FittedPart(long FleetId, bool IsHull, int PartTypeId);
}
