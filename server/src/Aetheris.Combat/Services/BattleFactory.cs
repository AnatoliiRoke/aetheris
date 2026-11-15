using System.Text.Json;
using System.Text.Json.Serialization;
using Aetheris.Combat.Configuration;
using Aetheris.Combat.Data;
using Aetheris.Combat.Data.Entities;
using Aetheris.Core.Configuration;
using Aetheris.Core.Time;
using Aetheris.Fleet;
using Aetheris.Fleet.Abstractions;
using Aetheris.Fleet.Api;
using Aetheris.World;
using Aetheris.World.Api;
using Microsoft.EntityFrameworkCore;
using EngineFieldObjectKinds = Aetheris.Combat.Engine.FieldObjectKinds;

namespace Aetheris.Combat.Services;

/// <summary>
/// Opens a battle in one transaction (task 00064).
/// </summary>
/// <remarks>
/// The bodies near the meeting are read once. A fleet that arrives while a battle is already
/// active in the sector, within the join radius, joins that battle and does not open a second one.
/// The two fleets that open a battle enter on the current cycle. A fleet that joins later enters
/// on the next cycle.
/// </remarks>
public sealed class BattleFactory
{
    /// <summary>The share of a side that is its centre.</summary>
    private const double CenterShare = 0.5d;

    /// <summary>How many right angles are in a full circle, used to name a quarter turn.</summary>
    private const double FullCircleQuadrants = 4d;

    /// <summary>The edge an attacker flies in from when the approach is along the first axis.</summary>
    public const string WestEdge = "west";

    /// <summary>The opposite of <see cref="WestEdge"/>.</summary>
    public const string EastEdge = "east";

    /// <summary>The edge an attacker flies in from when the approach is along the second axis.</summary>
    public const string SouthEdge = "south";

    /// <summary>The opposite of <see cref="SouthEdge"/>.</summary>
    public const string NorthEdge = "north";

    private static readonly double QuarterTurn = Math.PI / FullCircleQuadrants;

    private static readonly double ThreeQuarterTurn = (Math.PI + Math.PI + Math.PI) / FullCircleQuadrants;

    private readonly CombatDbContext _combat;
    private readonly IFleetModule _fleets;
    private readonly CombatUnitOfWork _work;
    private readonly IWorldModule _world;
    private readonly IGameConfig _config;
    private readonly IGameClock _clock;
    private readonly IEngagementPause _pause;
    private readonly ICombatCycleService _cycle;

    /// <summary>
    /// Initializes a new instance of the <see cref="BattleFactory"/> class.
    /// </summary>
    /// <param name="combat">The combat context.</param>
    /// <param name="fleets">The fleet contract.</param>
    /// <param name="work">The unit of the transaction.</param>
    /// <param name="world">The bodies near the meeting.</param>
    /// <param name="config">The game configuration.</param>
    /// <param name="clock">The game clock.</param>
    /// <param name="pause">Stops the orders of a fleet that enters.</param>
    /// <param name="cycle">Plans the end of the deployment.</param>
    public BattleFactory(
        CombatDbContext combat,
        IFleetModule fleets,
        CombatUnitOfWork work,
        IWorldModule world,
        IGameConfig config,
        IGameClock clock,
        IEngagementPause pause,
        ICombatCycleService cycle)
    {
        ArgumentNullException.ThrowIfNull(combat);
        ArgumentNullException.ThrowIfNull(fleets);
        ArgumentNullException.ThrowIfNull(work);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(pause);
        ArgumentNullException.ThrowIfNull(cycle);

        _combat = combat;
        _fleets = fleets;
        _work = work;
        _world = world;
        _config = config;
        _clock = clock;
        _pause = pause;
        _cycle = cycle;
    }

    /// <summary>
    /// Opens a battle or joins one that already covers the meeting.
    /// </summary>
    /// <param name="request">The meeting.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The battle.</returns>
    public Task<long> CreateAsync(CreateBattleRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return _work.RunAsync(() => CreateCoreAsync(request, cancellationToken), cancellationToken);
    }

    /// <summary>
    /// Finds the active battle of a fleet.
    /// </summary>
    /// <param name="fleetId">The fleet.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The battle, or <see langword="null"/>.</returns>
    public async Task<long?> FindOfFleetAsync(long fleetId, CancellationToken cancellationToken)
    {
        long? battleId = await (
                from link in _combat.CombatFleets.AsNoTracking()
                join battle in _combat.Battles.AsNoTracking() on link.BattleId equals battle.Id
                where link.FleetId == fleetId && link.LeftCycle == null && battle.State == BattleStates.Active
                select (long?)battle.Id)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return battleId;
    }

    /// <summary>
    /// Joins one fleet to a battle.
    /// </summary>
    /// <param name="battleId">The battle.</param>
    /// <param name="fleetId">The fleet.</param>
    /// <param name="approach">The direction the fleet flies in, or <see langword="null"/>.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>Whether the fleet is in the battle.</returns>
    public Task<bool> JoinAsync(long battleId, long fleetId, BattleApproach? approach, CancellationToken cancellationToken)
    {
        return _work.RunAsync(() => JoinCoreAsync(battleId, fleetId, approach, cancellationToken), cancellationToken);
    }

    /// <summary>
    /// Finds the active battles of many fleets in one read.
    /// </summary>
    /// <param name="fleetIds">The fleets.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The battles.</returns>
    public async Task<IReadOnlyList<ActiveBattlePlace>> FindActiveAsync(
        IReadOnlyCollection<long> fleetIds,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(fleetIds);

        if (fleetIds.Count == 0)
        {
            return [];
        }

        long[] ids = [.. fleetIds.Distinct()];

        return await (
                from link in _combat.CombatFleets.AsNoTracking()
                join battle in _combat.Battles.AsNoTracking() on link.BattleId equals battle.Id
                where ids.Contains(link.FleetId) && link.LeftCycle == null && battle.State == BattleStates.Active
                select new ActiveBattlePlace(battle.Id, link.FleetId, (int)battle.SectorId, battle.X, battle.Y, battle.Z))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<long> CreateCoreAsync(CreateBattleRequest request, CancellationToken cancellationToken)
    {
        long? attackerBattleId = await FindOfFleetAsync(request.AttackerFleetId, cancellationToken).ConfigureAwait(false);

        if (attackerBattleId is not null)
        {
            return attackerBattleId.Value;
        }

        long? targetBattleId = await FindOfFleetAsync(request.TargetFleetId, cancellationToken).ConfigureAwait(false);

        if (targetBattleId is not null)
        {
            await JoinCoreAsync(targetBattleId.Value, request.AttackerFleetId, ApproachOf(request), cancellationToken).ConfigureAwait(false);

            return targetBattleId.Value;
        }

        CombatSettings settings = CombatSettings.FromConfig(_config);
        long? nearbyId = await NearbyBattleAsync(request, settings.JoinRadius, cancellationToken).ConfigureAwait(false);

        if (nearbyId is not null)
        {
            await JoinCoreAsync(nearbyId.Value, request.AttackerFleetId, ApproachOf(request), cancellationToken).ConfigureAwait(false);
            await JoinCoreAsync(nearbyId.Value, request.TargetFleetId, null, cancellationToken).ConfigureAwait(false);

            return nearbyId.Value;
        }

        DateTimeOffset now = _clock.GameNow;
        CombatBattleEntity battle = new()
        {
            SectorId = request.SectorId,
            X = request.X,
            Y = request.Y,
            Z = request.Z,
            Seed = 0,
            State = BattleStates.Active,
            Cycle = 0,
            Phase = BattlePhases.Deploy,
            PhaseEndsAt = now,
            Version = 1,
            CreatedAt = now,
        };

        _combat.Battles.Add(battle);
        await _combat.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        battle.Seed = BattleSeed.Mix(battle.Id, now);

        double angle = request.ApproachX == 0d && request.ApproachY == 0d
            ? 0d
            : Math.Atan2(request.ApproachY, request.ApproachX);
        string attackerEdge = EdgeOf(angle);
        CombatSideEntity attackerSide = new()
        {
            BattleId = battle.Id,
            Role = BattleRoles.Attacker,
            ZoneJson = Zone(attackerEdge, angle, settings),
        };
        CombatSideEntity defenderSide = new()
        {
            BattleId = battle.Id,
            Role = BattleRoles.Defender,
            ZoneJson = Zone(Opposite(attackerEdge), angle + Math.PI, settings),
        };

        _combat.Sides.Add(attackerSide);
        _combat.Sides.Add(defenderSide);
        await _combat.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await AddFleetAsync(battle, attackerSide.Id, request.AttackerFleetId, battle.Cycle, null, cancellationToken).ConfigureAwait(false);
        await AddFleetAsync(battle, defenderSide.Id, request.TargetFleetId, battle.Cycle, null, cancellationToken).ConfigureAwait(false);
        await CopyBodiesAsync(battle, settings, cancellationToken).ConfigureAwait(false);
        await _pause.PauseForBattleAsync(request.AttackerFleetId, cancellationToken).ConfigureAwait(false);
        await _pause.PauseForBattleAsync(request.TargetFleetId, cancellationToken).ConfigureAwait(false);
        await _cycle.StartAsync(battle.Id, cancellationToken).ConfigureAwait(false);

        return battle.Id;
    }

    private static BattleApproach? ApproachOf(CreateBattleRequest request) =>
        request.ApproachX == 0d && request.ApproachY == 0d ? null : new BattleApproach(request.ApproachX, request.ApproachY, request.ApproachZ);

    private async Task<bool> JoinCoreAsync(long battleId, long fleetId, BattleApproach? approach, CancellationToken cancellationToken)
    {
        CombatBattleEntity? battle = await _combat.Battles
            .SingleOrDefaultAsync(entry => entry.Id == battleId && entry.State == BattleStates.Active, cancellationToken)
            .ConfigureAwait(false);

        if (battle is null)
        {
            return false;
        }

        if (await _combat.CombatFleets.AnyAsync(
                entry => entry.BattleId == battleId && entry.FleetId == fleetId,
                cancellationToken).ConfigureAwait(false))
        {
            return true;
        }

        List<CombatSideEntity> sides = await _combat.Sides
            .Where(entry => entry.BattleId == battleId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        CombatSideEntity attackerSide = sides.Single(entry => entry.Role == BattleRoles.Attacker);
        CombatSideEntity defenderSide = sides.Single(entry => entry.Role == BattleRoles.Defender);
        BattleFleetDto? fleet = await OwnerAsync(fleetId, cancellationToken).ConfigureAwait(false);

        if (fleet is null)
        {
            return false;
        }

        bool onDefender = await _combat.CombatFleets.AnyAsync(
                entry => entry.BattleId == battleId
                    && entry.SideId == defenderSide.Id
                    && entry.PlayerId == fleet.PlayerId
                    && entry.LeftCycle == null,
                cancellationToken)
            .ConfigureAwait(false);

        await AddFleetAsync(
            battle,
            onDefender ? defenderSide.Id : attackerSide.Id,
            fleetId,
            battle.Cycle + 1,
            approach is null || (approach.X == 0d && approach.Y == 0d) ? null : Math.Atan2(approach.Y, approach.X),
            cancellationToken).ConfigureAwait(false);
        await _pause.PauseForBattleAsync(fleetId, cancellationToken).ConfigureAwait(false);

        return true;
    }

    private async Task AddFleetAsync(
        CombatBattleEntity battle,
        long sideId,
        long fleetId,
        int enteredCycle,
        double? approachBearing,
        CancellationToken cancellationToken)
    {
        BattleFleetDto? fleet = await OwnerAsync(fleetId, cancellationToken).ConfigureAwait(false);

        if (fleet is null
            || await _combat.CombatFleets.AnyAsync(
                entry => entry.BattleId == battle.Id && entry.FleetId == fleetId,
                cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        _combat.CombatFleets.Add(new CombatFleetEntity
        {
            BattleId = battle.Id,
            SideId = sideId,
            FleetId = fleetId,
            PlayerId = fleet.PlayerId,
            EnteredCycle = enteredCycle,
            Ready = false,
            ApproachBearing = approachBearing,
        });
    }

    private async Task<long?> NearbyBattleAsync(CreateBattleRequest request, int joinRadius, CancellationToken cancellationToken)
    {
        List<CombatBattleEntity> battles = await _combat.Battles.AsNoTracking()
            .Where(entry => entry.SectorId == request.SectorId && entry.State == BattleStates.Active)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        double radius = joinRadius;
        CombatBattleEntity? nearest = null;
        double nearestDistance = 0d;

        foreach (CombatBattleEntity battle in battles)
        {
            double dx = battle.X - request.X;
            double dy = battle.Y - request.Y;
            double dz = battle.Z - request.Z;
            double distance = Math.Sqrt((dx * dx) + (dy * dy) + (dz * dz));

            if (distance <= radius && (nearest is null || distance < nearestDistance))
            {
                nearest = battle;
                nearestDistance = distance;
            }
        }

        return nearest?.Id;
    }

    private async Task CopyBodiesAsync(CombatBattleEntity battle, CombatSettings settings, CancellationToken cancellationToken)
    {
        double radius = Math.Max(settings.FieldWidth, settings.FieldHeight);
        IReadOnlyList<WorldBodyInRangeDto> bodies = await _world.GetBodiesAndFieldsAsync(
                (int)battle.SectorId,
                battle.X,
                battle.Y,
                battle.Z,
                radius,
                cancellationToken)
            .ConfigureAwait(false);

        foreach (WorldBodyInRangeDto body in bodies)
        {
            string? kind = body.ObjectClass == WorldObjectClasses.Planet
                ? EngineFieldObjectKinds.Planet
                : body.ObjectClass == WorldObjectClasses.AsteroidField
                    ? EngineFieldObjectKinds.AsteroidField
                    : null;

            if (kind is null)
            {
                continue;
            }

            _combat.FieldObjects.Add(new CombatFieldObjectEntity
            {
                BattleId = battle.Id,
                Kind = kind,
                X = ((body.X - battle.X) * settings.WorldToFieldScale) + (settings.FieldWidth * CenterShare),
                Y = ((body.Y - battle.Y) * settings.WorldToFieldScale) + (settings.FieldHeight * CenterShare),
                Z = (body.Z - battle.Z) * settings.WorldToFieldScale,
                Radius = body.Radius,
                BodyRef = body.BodyId,
            });
        }
    }

    internal static string EdgeOf(double angle)
    {
        if (angle >= -QuarterTurn && angle <= QuarterTurn)
        {
            return WestEdge;
        }

        if (angle > QuarterTurn && angle < ThreeQuarterTurn)
        {
            return SouthEdge;
        }

        if (angle < -QuarterTurn && angle > -ThreeQuarterTurn)
        {
            return NorthEdge;
        }

        return EastEdge;
    }

    private static string Opposite(string edge) => edge switch
    {
        WestEdge => EastEdge,
        EastEdge => WestEdge,
        NorthEdge => SouthEdge,
        _ => NorthEdge,
    };

    internal static string Zone(string edge, double angle, CombatSettings settings)
    {
        int depth = settings.DeployZoneDepth;
        int width = settings.FieldWidth;
        int height = settings.FieldHeight;
        (double minX, double minY, double maxX, double maxY) = edge switch
        {
            WestEdge => (0d, 0d, (double)depth, (double)height),
            EastEdge => ((double)width - depth, 0d, (double)width, (double)height),
            SouthEdge => (0d, 0d, (double)width, (double)depth),
            _ => (0d, (double)height - depth, (double)width, (double)height),
        };

        return JsonSerializer.Serialize(new DeployZone(edge, minX, minY, maxX, maxY, depth, angle));
    }

    private sealed record DeployZone(
        [property: JsonPropertyName("edge")] string Edge,
        [property: JsonPropertyName("minX")] double MinX,
        [property: JsonPropertyName("minY")] double MinY,
        [property: JsonPropertyName("maxX")] double MaxX,
        [property: JsonPropertyName("maxY")] double MaxY,
        [property: JsonPropertyName("depth")] int Depth,
        [property: JsonPropertyName("angle")] double Angle);

    private async Task<BattleFleetDto?> OwnerAsync(long fleetId, CancellationToken cancellationToken)
    {
        IReadOnlyList<BattleFleetDto> fleets = await _fleets.GetBattleFleetsAsync([fleetId], cancellationToken).ConfigureAwait(false);

        return fleets.Count == 0 ? null : fleets[0];
    }
}
