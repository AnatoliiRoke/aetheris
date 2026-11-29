using Aetheris.Core.Configuration;
using Aetheris.Core.Errors;
using Aetheris.Core.Time;
using Aetheris.Fleet.Api;
using Aetheris.Fleet.Configuration;
using Aetheris.Fleet.Data;
using Aetheris.Fleet.Data.Entities;
using Aetheris.Production.Api;
using Aetheris.World;
using Aetheris.World.Api;
using Microsoft.EntityFrameworkCore;

namespace Aetheris.Fleet.Services;

/// <summary>
/// Foresees what the holds of a fleet carry after every order of extraction of a flight plan that the
/// player is writing (the window of the flight plan shows it under every such order).
/// </summary>
/// <remarks>
/// <para>
/// The orders are gone through one after another as the fleet would carry them out: a flight brings the
/// fleet to its target, the return to its home body, a load and an unload change the holds by their
/// lists, and an order of extraction works in cycles at the place where the fleet stands, by the same
/// rules and the same data as the real cycles (<see cref="FleetExtractionService"/>, the processing of a
/// field by the world, the length of a cycle from the configuration). A field that is mined by several
/// orders of the plan keeps the mass the earlier orders left.
/// </para>
/// <para>
/// The answer is a forecast: the holds are counted as one room, a load is taken as made whole, and a field
/// that another fleet mines meanwhile gives less. The service reads and changes nothing.
/// </para>
/// </remarks>
public sealed class FlightPlanMineEstimateService
{
    private readonly FleetDbContext _dbContext;
    private readonly FleetExtractionService _extraction;
    private readonly FleetHoldService _holds;
    private readonly FleetFlightService _flights;
    private readonly FleetMinePlaceService _minePlaces;
    private readonly IWorldModule _world;
    private readonly IPartStock _parts;
    private readonly IGameClock _clock;
    private readonly IGameConfig _config;

    /// <summary>
    /// Initializes a new instance of the <see cref="FlightPlanMineEstimateService"/> class.
    /// </summary>
    /// <param name="dbContext">The fleet context.</param>
    /// <param name="extraction">The rules of the extraction.</param>
    /// <param name="holds">The holds of the ships of the fleets.</param>
    /// <param name="flights">The places of the fleets and of the targets.</param>
    /// <param name="minePlaces">Finds the place an extraction takes from.</param>
    /// <param name="world">The world module.</param>
    /// <param name="parts">The facts of the parts, for the weight of a loaded module.</param>
    /// <param name="clock">The game clock.</param>
    /// <param name="config">The game configuration.</param>
    public FlightPlanMineEstimateService(
        FleetDbContext dbContext,
        FleetExtractionService extraction,
        FleetHoldService holds,
        FleetFlightService flights,
        FleetMinePlaceService minePlaces,
        IWorldModule world,
        IPartStock parts,
        IGameClock clock,
        IGameConfig config)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(extraction);
        ArgumentNullException.ThrowIfNull(holds);
        ArgumentNullException.ThrowIfNull(flights);
        ArgumentNullException.ThrowIfNull(minePlaces);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(config);

        _dbContext = dbContext;
        _extraction = extraction;
        _holds = holds;
        _flights = flights;
        _minePlaces = minePlaces;
        _world = world;
        _parts = parts;
        _clock = clock;
        _config = config;
    }

    /// <summary>
    /// Foresees the holds of a fleet after every order of extraction of a plan.
    /// </summary>
    /// <param name="playerId">The player; a fleet of another player is refused.</param>
    /// <param name="fleetId">The fleet.</param>
    /// <param name="orders">The orders of the plan, as the window would write them.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The forecast of every order of extraction, in the order of the plan.</returns>
    /// <exception cref="GameException">The fleet does not exist or belongs to another player.</exception>
    public async Task<FlightPlanMineEstimateDto> EstimateAsync(
        string playerId,
        long fleetId,
        IReadOnlyList<FlightPlanOrderInput> orders,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(playerId);
        ArgumentNullException.ThrowIfNull(orders);

        FleetEntity fleet = await _dbContext.Fleets.AsNoTracking()
            .SingleOrDefaultAsync(entry => entry.Id == fleetId && entry.PlayerId == playerId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new GameException(FleetErrorCodes.FleetUnknown, "The fleet does not exist.");

        FleetSettings settings = FleetSettings.From(_config);

        // The forecast is made for a plan the fleet may be given, so it holds no more orders than a plan.
        if (orders.Count > settings.FlightPlanMaxOrders)
        {
            throw new GameException(FleetErrorCodes.FlightPlanTooManyOrders, "The plan has more orders than a plan may hold.");
        }

        if (!orders.Any(order => order.TypeCode == FlightOrderTypes.Mine))
        {
            return new FlightPlanMineEstimateDto([]);
        }

        IReadOnlyList<FleetExtractionService.ExtractionModules> modules =
            await _extraction.ModulesAsync(fleet.Id, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ShipHold> holds = await _holds.ReadAsync(fleet.Id, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<int, decimal> weights = await _holds.ReadResourceWeightsAsync(cancellationToken).ConfigureAwait(false);

        Dictionary<int, long> carried = await _dbContext.FleetCargos.AsNoTracking()
            .Where(cargo => cargo.FleetId == fleet.Id && cargo.Amount > 0)
            .ToDictionaryAsync(cargo => cargo.ResourceId, cargo => cargo.Amount, cancellationToken)
            .ConfigureAwait(false);

        HoldState hold = new(holds.Sum(entry => entry.Capacity), holds.Sum(entry => entry.Carried), carried);
        IReadOnlyDictionary<int, PartRecipeFacts>? partFacts = null;
        Dictionary<long, long> fieldMasses = [];
        IReadOnlySet<string> placeKinds = FleetExtractionService.PlaceKinds(modules);
        int cycleSeconds = settings.ExtractionCycleSeconds;
        long mined = 0;

        WorldPlaceDto? position = await _flights.CurrentPlaceAsync(fleet, null, _clock.GameNow, cancellationToken).ConfigureAwait(false);
        List<MineOrderEstimateDto> estimates = [];

        for (int index = 0; index < orders.Count; index++)
        {
            FlightPlanOrderInput order = orders[index];

            switch (order.TypeCode)
            {
                case FlightOrderTypes.Fly:
                case FlightOrderTypes.Hyperfly:
                case FlightOrderTypes.Jump:
                    position = await _flights.ResolveAsync(FlightTarget.Of(order), cancellationToken).ConfigureAwait(false);
                    break;

                case FlightOrderTypes.Return:
                    position = await _world.GetPlanetPlaceAsync(fleet.HomePlanetId, cancellationToken).ConfigureAwait(false);
                    break;

                case FlightOrderTypes.Attack:
                    // The battle ends wherever the enemy was caught: the place after it is not known.
                    position = null;
                    break;

                case FlightOrderTypes.Load:
                case FlightOrderTypes.Unload:
                    IReadOnlyList<CargoItem> items = CargoOrderParameters.ReadItems(order.Parameters) ?? [];

                    if (items.Any(item => item.Kind == CargoItemKinds.Part))
                    {
                        partFacts ??= await _parts.GetPartFactsAsync(cancellationToken).ConfigureAwait(false);
                    }

                    hold.Apply(order.TypeCode == FlightOrderTypes.Load, items, weights, partFacts);
                    break;

                case FlightOrderTypes.Mine:
                    MineResult result = await MineAsync(
                        modules,
                        placeKinds,
                        position,
                        order.DurationSeconds,
                        cycleSeconds,
                        hold,
                        weights,
                        fieldMasses,
                        cancellationToken).ConfigureAwait(false);
                    mined += result.Mined;
                    estimates.Add(new MineOrderEstimateDto(index + 1, hold.Resources, mined, hold.Free <= 0, result.NoteCode));
                    break;
            }
        }

        return new FlightPlanMineEstimateDto(estimates);
    }

    /// <summary>
    /// Foresees one order of extraction: the cycles at the place where the fleet stands until the time is
    /// up, the holds are full or the place has nothing left (the same ends as the real cycles).
    /// </summary>
    private async Task<MineResult> MineAsync(
        IReadOnlyList<FleetExtractionService.ExtractionModules> modules,
        IReadOnlySet<string> placeKinds,
        WorldPlaceDto? position,
        long durationSeconds,
        int cycleSeconds,
        HoldState hold,
        IReadOnlyDictionary<int, decimal> weights,
        Dictionary<long, long> fieldMasses,
        CancellationToken cancellationToken)
    {
        if (modules.Count == 0)
        {
            return new MineResult(0, MineEstimateNotes.NoModule);
        }

        if (position is null)
        {
            return new MineResult(0, MineEstimateNotes.PlaceUnknown);
        }

        WorldPlaceDto? place = await _minePlaces.FindAsync(position, placeKinds, cancellationToken).ConfigureAwait(false);

        if (place?.ObjectId is not { } objectId || !FleetExtractionService.CanExtract(modules, place.ObjectClass))
        {
            return new MineResult(0, MineEstimateNotes.NothingHere);
        }

        PlaceContentDto? content = await _world.GetPlaceContentAsync(objectId, cancellationToken).ConfigureAwait(false);

        if (content is null)
        {
            return new MineResult(0, MineEstimateNotes.NothingHere);
        }

        string placeKind = content.Object.ObjectClass;
        IReadOnlyList<CompositionDto>? shares = SharesOf(content);
        IReadOnlyDictionary<int, IReadOnlyList<int>> groups = await GroupResourceIdsAsync(modules, placeKind, cancellationToken).ConfigureAwait(false);
        long? fieldId = content.Object.AsteroidFieldId;

        if (fieldId is { } knownField && !fieldMasses.ContainsKey(knownField))
        {
            fieldMasses[knownField] = content.Mass;
        }

        long mined = 0;
        long elapsed = 0;
        int period = durationSeconds > 0 ? (int)Math.Min(durationSeconds, cycleSeconds) : cycleSeconds;
        bool anyYield = false;

        while (hold.Free > 0 && period > 0)
        {
            List<ResourceAmount> yields = [];
            bool placeGone = false;
            long mass = FleetExtractionService.CycleMass(modules, placeKind, period);

            if (mass > 0 && fieldId is { } field && shares is not null)
            {
                ExtractionResult result = FieldExtractionPreview.Extract(fieldMasses[field], shares, mass, hold.Free, weights);
                fieldMasses[field] = result.RemainingMass;
                yields.AddRange(result.YieldIds);
                placeGone = result.Depleted;
            }

            yields.AddRange(FleetExtractionService.RuleYields(modules, placeKind, shares, groups, period));

            if (yields.Count == 0)
            {
                break;
            }

            anyYield = true;
            long taken = hold.Store(yields, weights);
            mined += taken;
            elapsed += period;

            bool timeUp = durationSeconds > 0 && elapsed >= durationSeconds;

            // A cycle whose yield fits nowhere ends the order the same way as full holds.
            if (timeUp || placeGone || taken <= 0)
            {
                break;
            }

            period = durationSeconds > 0 ? (int)Math.Clamp(durationSeconds - elapsed, 1L, cycleSeconds) : cycleSeconds;
        }

        return new MineResult(mined, anyYield || hold.Free <= 0 ? null : MineEstimateNotes.NothingHere);
    }

    /// <summary>
    /// The shares of the composition of a place: of its field or of its nebula, or <see langword="null"/>
    /// when the place has none (a gas giant), as the real cycles read them.
    /// </summary>
    private static IReadOnlyList<CompositionDto>? SharesOf(PlaceContentDto place)
    {
        if (place.Object.AsteroidFieldId is { } fieldId)
        {
            return [.. place.Compositions.Where(share => share.AsteroidFieldId == fieldId)];
        }

        if (place.Object.NebulaId is { } nebulaId)
        {
            return [.. place.Compositions.Where(share => share.NebulaId == nebulaId)];
        }

        return null;
    }

    /// <summary>
    /// The resources of the groups the rows of the modules name for a kind of place, from the catalog of
    /// the resources of the world.
    /// </summary>
    private async Task<IReadOnlyDictionary<int, IReadOnlyList<int>>> GroupResourceIdsAsync(
        IReadOnlyList<FleetExtractionService.ExtractionModules> modules,
        string placeKind,
        CancellationToken cancellationToken)
    {
        HashSet<int> groupIds =
        [
            .. modules
                .SelectMany(module => module.Rules)
                .Where(rule => rule.PlaceKind == placeKind && rule.ResourceGroupId is not null)
                .Select(rule => rule.ResourceGroupId!.Value),
        ];

        if (groupIds.Count == 0)
        {
            return new Dictionary<int, IReadOnlyList<int>>();
        }

        ResourceCatalog catalog = await _world.GetResourceCatalogAsync(cancellationToken).ConfigureAwait(false);

        return groupIds.ToDictionary(
            groupId => groupId,
            groupId => (IReadOnlyList<int>)[.. catalog.Resources.Where(resource => resource.ResourceGroupId == groupId).Select(resource => resource.Id)]);
    }

    /// <summary>
    /// What one order of extraction took and why it took nothing.
    /// </summary>
    /// <param name="Mined">The units of the resources the order took.</param>
    /// <param name="NoteCode">Why the order takes nothing, or <see langword="null"/>.</param>
    private sealed record MineResult(long Mined, string? NoteCode);

    /// <summary>
    /// The holds of the fleet as one room while the plan is gone through.
    /// </summary>
    private sealed class HoldState(long capacity, decimal carriedMass, Dictionary<int, long> resources)
    {
        private decimal _mass = carriedMass;

        /// <summary>
        /// Gets the free room of the holds, in whole tonnes.
        /// </summary>
        public long Free => Math.Max(0L, capacity - (long)decimal.Ceiling(_mass));

        /// <summary>
        /// Gets the units of all the resources in the holds.
        /// </summary>
        public long Resources => resources.Values.Sum();

        /// <summary>
        /// Puts the yield of a cycle into the holds, as much of every resource as fits.
        /// </summary>
        /// <returns>The units that went in.</returns>
        public long Store(IReadOnlyList<ResourceAmount> yields, IReadOnlyDictionary<int, decimal> weights)
        {
            long stored = 0;

            foreach (ResourceAmount yield in yields)
            {
                decimal weight = weights.GetValueOrDefault(yield.ResourceId);

                if (weight <= 0m || yield.Amount <= 0)
                {
                    continue;
                }

                long taken = Math.Min(yield.Amount, ShipHold.UnitsThatFit(Free, weight));

                if (taken <= 0)
                {
                    continue;
                }

                _mass += ShipHold.RoomOf(taken, weight);
                resources[yield.ResourceId] = resources.GetValueOrDefault(yield.ResourceId) + taken;
                stored += taken;
            }

            return stored;
        }

        /// <summary>
        /// Changes the holds by the list of a load or of an unload: a load is taken as made whole as far as
        /// the room goes, an unload puts out as much as the holds carry.
        /// </summary>
        public void Apply(
            bool isLoad,
            IReadOnlyList<CargoItem> items,
            IReadOnlyDictionary<int, decimal> weights,
            IReadOnlyDictionary<int, PartRecipeFacts>? partFacts)
        {
            foreach (CargoItem item in items)
            {
                bool isResource = item.Kind == CargoItemKinds.Resource;
                decimal weight = isResource
                    ? weights.GetValueOrDefault(item.Id)
                    : partFacts?.GetValueOrDefault(item.Id)?.Weight ?? 0m;

                if (weight <= 0m || item.Amount <= 0)
                {
                    continue;
                }

                if (isLoad)
                {
                    long taken = Math.Min(item.Amount, ShipHold.UnitsThatFit(Free, weight));
                    _mass += taken * weight;

                    if (isResource && taken > 0)
                    {
                        resources[item.Id] = resources.GetValueOrDefault(item.Id) + taken;
                    }

                    continue;
                }

                long putOut = isResource ? Math.Min(item.Amount, resources.GetValueOrDefault(item.Id)) : item.Amount;
                _mass = Math.Max(0m, _mass - (putOut * weight));

                if (isResource)
                {
                    resources[item.Id] = resources.GetValueOrDefault(item.Id) - putOut;
                }
            }
        }
    }
}

/// <summary>
/// The codes that say why an order of extraction of a plan is foreseen to take nothing.
/// </summary>
public static class MineEstimateNotes
{
    /// <summary>No ship of the fleet has a module of extraction.</summary>
    public const string NoModule = "no_module";

    /// <summary>The place where the fleet stands holds nothing its modules take.</summary>
    public const string NothingHere = "nothing_here";

    /// <summary>The place where the fleet stands is not known before the order (after an attack).</summary>
    public const string PlaceUnknown = "place_unknown";
}
