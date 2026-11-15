using System.Text.Json;
using System.Text.Json.Serialization;
using Aetheris.Fleet.Data;
using Aetheris.Planets;
using Aetheris.Production;
using Aetheris.Production.Api;
using Aetheris.Requirements;
using Microsoft.EntityFrameworkCore;

namespace Aetheris.Fleet.Services;

/// <summary>
/// Writes the data the fleet module needs when the server starts: the hull levels a shipyard opens (task 00039),
/// the shutdown order of the existing slots (task 00062) and the default formation of the fleets that have none
/// (task 00071).
/// </summary>
/// <remarks>
/// A row that already names the shipyard is left as it is. A deleted row is written again on
/// the next start. A hull the catalog does not have is skipped: the ladder is not invented.
/// The migrations carry no data: whatever a new table or column needs to be filled with is written here.
/// </remarks>
public sealed class FleetBootstrapService
{
    private const string LadderResource = "Aetheris.Fleet.hull-shipyard-levels.json";

    private readonly IProductionModule _production;
    private readonly IPlanetsModule _planets;
    private readonly IRequirementsModule _requirements;
    private readonly FleetDbContext _dbContext;
    private readonly BattleFormationService _formations;

    /// <summary>
    /// Initializes a new instance of the <see cref="FleetBootstrapService"/> class.
    /// </summary>
    /// <param name="production">The catalog of the parts.</param>
    /// <param name="planets">The buildings, for the shipyard.</param>
    /// <param name="requirements">The requirements of the hulls.</param>
    /// <param name="dbContext">The context of the module.</param>
    /// <param name="formations">The battle formations of the fleets.</param>
    public FleetBootstrapService(
        IProductionModule production,
        IPlanetsModule planets,
        IRequirementsModule requirements,
        FleetDbContext dbContext,
        BattleFormationService formations)
    {
        ArgumentNullException.ThrowIfNull(production);
        ArgumentNullException.ThrowIfNull(planets);
        ArgumentNullException.ThrowIfNull(requirements);
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(formations);

        _production = production;
        _planets = planets;
        _requirements = requirements;
        _dbContext = dbContext;
        _formations = formations;
    }

    /// <summary>
    /// Adds the missing rows. A repeated call changes nothing that is already there.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>How many rows were added, and the codes of the ladder that have no part.</returns>
    public async Task<FleetBootstrapResult> EnsureAsync(CancellationToken cancellationToken = default)
    {
        int slotsFilled = await FillSlotOrdersAsync(cancellationToken).ConfigureAwait(false);
        int formationsCreated = await EnsureFormationsAsync(cancellationToken).ConfigureAwait(false);
        int? shipyardTypeId = await _planets.FindBuildingTypeIdByClassAsync(BuildingClasses.Shipyard, cancellationToken).ConfigureAwait(false);

        if (shipyardTypeId is not int buildingTypeId)
        {
            return new FleetBootstrapResult(0, [], slotsFilled, formationsCreated);
        }

        HullLadder ladder = Load();
        IReadOnlyDictionary<string, int> partIds = await _production.FindPartIdsByFileCodeAsync(
            [.. ladder.Hulls.Select(hull => hull.Code).Where(code => !string.IsNullOrEmpty(code))],
            cancellationToken).ConfigureAwait(false);
        int added = 0;
        List<string> missing = [];

        foreach (HullLevel hull in ladder.Hulls)
        {
            if (string.IsNullOrEmpty(hull.Code) || !partIds.TryGetValue(hull.Code, out int partTypeId))
            {
                if (!string.IsNullOrEmpty(hull.Code))
                {
                    missing.Add(hull.Code);
                }

                continue;
            }

            if (await _requirements.EnsureModuleBuildingLevelAsync(partTypeId, buildingTypeId, hull.ShipyardLevel, cancellationToken).ConfigureAwait(false))
            {
                added++;
            }
        }

        return new FleetBootstrapResult(added, missing, slotsFilled, formationsCreated);
    }

    /// <summary>
    /// Gives the existing slots the shutdown order of the group of their part. It runs only in the state the column
    /// leaves behind: slots exist and every one of them still holds the default of the column, so no player has
    /// reordered anything yet and a later start does not touch an order a player has set.
    /// </summary>
    private async Task<int> FillSlotOrdersAsync(CancellationToken cancellationToken)
    {
        bool untouched = await _dbContext.ShipDesignSlots.AnyAsync(cancellationToken).ConfigureAwait(false)
            && !await _dbContext.ShipDesignSlots
                .AnyAsync(slot => slot.PowerPriority != FleetDbContext.SlotPowerPriorityDefault, cancellationToken)
                .ConfigureAwait(false);

        if (!untouched)
        {
            return 0;
        }

        ShipCatalogDto catalog = await _production.GetShipCatalogAsync(cancellationToken).ConfigureAwait(false);
        int filled = 0;

        foreach (IGrouping<short, int> group in catalog.Modules
            .Where(module => module.DefaultPowerPriority is not null)
            .GroupBy(module => module.DefaultPowerPriority!.Value, module => module.Id))
        {
            int[] partTypeIds = [.. group];
            short priority = group.Key;

            filled += await _dbContext.ShipDesignSlots
                .Where(slot => partTypeIds.Contains(slot.PartTypeId))
                .ExecuteUpdateAsync(setters => setters.SetProperty(slot => slot.PowerPriority, priority), cancellationToken)
                .ConfigureAwait(false);
        }

        return filled;
    }

    /// <summary>
    /// Gives every fleet that has no battle formation its default one, with one squadron that holds all its ships.
    /// </summary>
    private async Task<int> EnsureFormationsAsync(CancellationToken cancellationToken)
    {
        List<long> fleetIds = await _dbContext.Fleets.AsNoTracking()
            .Where(fleet => !_dbContext.BattleFormations.Any(formation => formation.FleetId == fleet.Id))
            .Select(fleet => fleet.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (long fleetId in fleetIds)
        {
            await _formations.SyncAsync(fleetId, cancellationToken).ConfigureAwait(false);
        }

        return fleetIds.Count;
    }

    private static HullLadder Load()
    {
        using Stream stream = typeof(FleetBootstrapService).Assembly.GetManifestResourceStream(LadderResource)
            ?? throw new InvalidOperationException($"The assembly has no resource '{LadderResource}'.");

        return JsonSerializer.Deserialize<HullLadder>(stream)
            ?? throw new InvalidOperationException($"The resource '{LadderResource}' is empty.");
    }

    private sealed class HullLadder
    {
        [JsonPropertyName("hulls")]
        public List<HullLevel> Hulls { get; set; } = [];
    }

    private sealed class HullLevel
    {
        [JsonPropertyName("code")]
        public string Code { get; set; } = string.Empty;

        [JsonPropertyName("shipyard_level")]
        public int ShipyardLevel { get; set; }
    }
}

/// <summary>
/// What the preparation of the fleet wrote (task 00039).
/// </summary>
/// <param name="HullRequirementsAdded">How many hull rows were added.</param>
/// <param name="MissingHullCodes">The codes of the ladder that have no part in the catalog.</param>
/// <param name="SlotOrdersFilled">How many slots got the shutdown order of their group.</param>
/// <param name="FormationsCreated">How many fleets got their default formation.</param>
public sealed record FleetBootstrapResult(
    int HullRequirementsAdded,
    IReadOnlyList<string> MissingHullCodes,
    int SlotOrdersFilled = 0,
    int FormationsCreated = 0);
