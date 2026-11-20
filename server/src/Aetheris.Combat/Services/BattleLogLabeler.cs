using Aetheris.Combat.Data;
using Aetheris.Fleet.Api;
using Aetheris.Production;
using Aetheris.Production.Api;
using Microsoft.EntityFrameworkCore;

namespace Aetheris.Combat.Services;

/// <summary>
/// The names the log of a cycle needs to say who did what (task 00074): the names of the squadrons of the player, the projects of his ships,
/// the classes of the hulls and the names of the modules. A project of the other side is never read.
/// </summary>
/// <param name="SquadronNames">The names of the squadrons that have one, by squadron.</param>
/// <param name="ProjectNames">The names of the projects of the own ships, by ship.</param>
/// <param name="ClassKeys">The keys of the names of the classes of the hulls, by group of the hull.</param>
/// <param name="ModuleKeys">The keys of the names of the modules, by part.</param>
public sealed record LogLabels(
    IReadOnlyDictionary<int, string> SquadronNames,
    IReadOnlyDictionary<long, string> ProjectNames,
    IReadOnlyDictionary<int, string> ClassKeys,
    IReadOnlyDictionary<int, string> ModuleKeys)
{
    /// <summary>Gets labels that name nothing.</summary>
    public static LogLabels Empty { get; } = new(new Dictionary<int, string>(), new Dictionary<long, string>(), new Dictionary<int, string>(), new Dictionary<int, string>());
}

/// <summary>
/// Reads the names the log of a cycle needs, in a fixed number of reads.
/// </summary>
public sealed class BattleLogLabeler
{
    private readonly CombatDbContext _dbContext;
    private readonly ICombatFleets _fleets;
    private readonly IProductionModule _production;

    /// <summary>
    /// Initializes a new instance of the <see cref="BattleLogLabeler"/> class.
    /// </summary>
    /// <param name="dbContext">The combat context.</param>
    /// <param name="fleets">The fleets of the battles.</param>
    /// <param name="production">The catalog of the ships.</param>
    public BattleLogLabeler(CombatDbContext dbContext, ICombatFleets fleets, IProductionModule production)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(fleets);
        ArgumentNullException.ThrowIfNull(production);

        _dbContext = dbContext;
        _fleets = fleets;
        _production = production;
    }

    /// <summary>
    /// Reads the names.
    /// </summary>
    /// <param name="battleId">The battle.</param>
    /// <param name="ownShipIds">The ships of the player that the log names.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The labels.</returns>
    public async Task<LogLabels> ReadAsync(long battleId, IReadOnlyCollection<long> ownShipIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(ownShipIds);

        Dictionary<int, string> squadronNames = (await _dbContext.Squadrons.AsNoTracking()
            .Where(entry => entry.BattleId == battleId && entry.Name != string.Empty)
            .Select(entry => new { entry.Id, entry.Name })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false))
            .ToDictionary(entry => checked((int)entry.Id), entry => entry.Name);
        IReadOnlyList<BattleShipDto> ships = ownShipIds.Count == 0 ? [] : await _fleets.GetBattleShipsAsync(ownShipIds, cancellationToken).ConfigureAwait(false);
        ShipCatalogDto catalog = await _production.GetShipCatalogAsync(cancellationToken).ConfigureAwait(false);

        return new LogLabels(
            squadronNames,
            ships.Where(ship => ship.DesignName != string.Empty).ToDictionary(ship => ship.ShipId, ship => ship.DesignName),
            catalog.Hulls.GroupBy(hull => hull.PartGroupId).ToDictionary(group => group.Key, group => group.First().PartGroupNameKey),
            catalog.Modules.ToDictionary(module => module.Id, module => module.NameKey));
    }
}
