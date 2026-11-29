using Aetheris.Core.Commands;
using Aetheris.Core.Data;
using Aetheris.Core.Scheduling;
using Aetheris.Fleet.Abstractions;
using Aetheris.Fleet.Api;
using Aetheris.Fleet.Data;
using Aetheris.Fleet.Events;
using Aetheris.Fleet.Services;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Aetheris.Fleet;

/// <summary>
/// The registration of the fleet module and its endpoints (task 00038).
/// </summary>
public static class FleetServiceCollectionExtensions
{
    /// <summary>
    /// Adds the fleet module to the services of the server: its database context on the
    /// connection of the request and its services.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The same collection.</returns>
    /// <remarks>
    /// The host provides <see cref="IDatabaseSession"/>, the counters of the neutral codes and
    /// the texts of the game data.
    /// </remarks>
    public static IServiceCollection AddFleetModule(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddDbContext<FleetDbContext>((serviceProvider, options) =>
            FleetDatabase.Configure(options, serviceProvider.GetRequiredService<IDatabaseSession>().Connection));

        services.AddScoped<FleetUnitOfWork>();
        services.AddScoped<ShipDesignService>();
        services.AddScoped<ShipyardQueueService>();
        services.AddScoped<PlayerShipAdminService>();
        services.AddScoped<FleetFormationService>();
        services.AddScoped<FleetBattleReadService>();
        services.AddScoped<BattleFormationService>();
        services.AddScoped<BattleResultService>();
        services.AddScoped<FlightPlanService>();
        services.AddScoped<FleetBootstrapService>();
        services.AddScoped<FleetExtractionService>();
        services.AddScoped<FleetScanService>();
        services.AddScoped<FleetHoldService>();
        services.AddScoped<FleetOrdersService>();
        services.AddScoped<FleetCargoService>();
        services.AddScoped<FleetColonizeService>();
        services.AddScoped<FleetSpeedService>();
        services.AddScoped<FleetFlightService>();
        services.AddScoped<FleetMapService>();
        services.AddScoped<FleetExtractionCycleService>();
        services.AddScoped<FleetMinePlaceService>();
        services.AddScoped<FlightPlanMineEstimateService>();
        services.AddScoped<FleetReportService>();
        services.AddScoped<EngineKindsReader>();
        services.AddScoped<FlightLegPlanner>();
        services.AddScoped<FlightChainResolver>();
        services.AddScoped<FuelPlanner>();
        services.AddScoped<FuelService>();
        services.AddScoped<FlightPlanRunner>();
        services.AddScoped<IAttackRules, DefaultAttackRules>();
        services.AddScoped<FleetSightService>();
        services.AddScoped<DetectionRangeService>();
        services.AddScoped<AttackOrderService>();
        services.AddScoped<InterceptService>();
        services.AddScoped<EngagementPauseService>();
        services.AddScoped<IEngagementPause, EngagementPauseService>(provider => provider.GetRequiredService<EngagementPauseService>());
        services.AddScoped<PursuitService>();
        services.AddScoped<IScheduledEventHandler, AttackContactHandler>();
        services.AddScoped<IScheduledEventHandler, InterceptCheckHandler>();
        services.AddScoped<IScheduledEventHandler, PlanChangedHandler>();
        services.AddScoped<IScheduledEventHandler, ShipyardCompleteHandler>();
        services.AddScoped<IScheduledEventHandler, FleetExtractionCycleHandler>();
        services.AddScoped<IScheduledEventHandler, FleetArrivalHandler>();
        services.AddScoped<IScheduledEventHandler, FleetWaitHandler>();
        services.AddScoped<IScheduledEventHandler, FleetScanHandler>();
        services.AddScoped<IScheduledEventHandler, ColonizeCompleteHandler>();

        services.AddCommand<CreateShipDesignCommand>();
        services.AddCommand<RenameShipDesignCommand>();
        services.AddCommand<SaveShipDesignCommand>();
        services.AddCommand<ArchiveShipDesignCommand>();
        services.AddCommand<EnqueueShipyardCommand>();
        services.AddCommand<CancelShipyardCommand>();
        services.AddCommand<DisassembleShipCommand>();
        services.AddCommand<RepairShipCommand>();
        services.AddCommand<CreateFleetCommand>();
        services.AddCommand<AddFleetShipsCommand>();
        services.AddCommand<RemoveFleetShipsCommand>();
        services.AddCommand<TransferFleetShipsCommand>();
        services.AddCommand<RenameFleetCommand>();
        services.AddCommand<SaveBattleFormationCommand>();
        services.AddCommand<CreateBattleFormationCommand>();
        services.AddCommand<CopyBattleFormationCommand>();
        services.AddCommand<DeleteBattleFormationCommand>();
        services.AddCommand<SetDefaultBattleFormationCommand>();
        services.AddCommand<DissolveFleetCommand>();
        services.AddCommand<CreateFlightPlanCommand>();
        services.AddCommand<SaveFlightPlanCommand>();
        services.AddCommand<DeleteFlightPlanCommand>();
        services.AddCommand<StopFlightPlanCommand>();
        services.AddCommand<ExecuteFlightPlanCommand>();
        services.AddCommand<ColonizeFlightPlanCommand>();
        services.AddCommand<FleetCargoLoadCommand>();
        services.AddCommand<FleetCargoUnloadCommand>();

        // The module keeps tables of its own, so it works on the context of the request, which
        // lives in the scope.
        services.AddScoped<IFleetModule, FleetModule>();

        return services;
    }

    /// <summary>
    /// Maps the endpoints of the module.
    /// </summary>
    /// <param name="endpoints">The endpoint builder.</param>
    /// <returns>The same builder.</returns>
    public static IEndpointRouteBuilder MapEndpoints(IEndpointRouteBuilder endpoints) =>
        FleetEndpoints.Map(endpoints);

    /// <summary>
    /// Maps the ship projects of a player on the secured admin group.
    /// </summary>
    /// <param name="secured">The secured admin group.</param>
    /// <returns>The same group.</returns>
    public static RouteGroupBuilder MapAdminEndpoints(RouteGroupBuilder secured) =>
        FleetPlayerAdminEndpoints.Map(secured);
}
