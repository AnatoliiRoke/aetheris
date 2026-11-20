using Aetheris.Combat.Api;
using Aetheris.Combat.Data;
using Aetheris.Combat.Events;
using Aetheris.Combat.Services;
using Aetheris.Core.Admin;
using Aetheris.Core.Commands;
using Aetheris.Core.Data;
using Aetheris.Core.Scheduling;
using Aetheris.Fleet.Abstractions;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Aetheris.Combat;

/// <summary>
/// The registration of the combat module (task 00062).
/// </summary>
public static class CombatServiceCollectionExtensions
{
    /// <summary>
    /// Adds the combat module: its context on the connection of the request and its services.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The same collection.</returns>
    public static IServiceCollection AddCombatModule(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddDbContext<CombatDbContext>((serviceProvider, options) =>
            CombatDatabase.Configure(options, serviceProvider.GetRequiredService<IDatabaseSession>().Connection));

        services.AddScoped<CombatUnitOfWork>();
        services.AddScoped<CombatReferenceAdminService>();
        services.AddScoped<IAdminReferenceService>(serviceProvider => serviceProvider.GetRequiredService<CombatReferenceAdminService>());
        services.AddScoped<CombatBootstrapService>();
        services.AddScoped<BattleFactory>();
        services.AddScoped<IBattleReferenceCodes, BattleReferenceCodeSource>();
        services.AddScoped<BattleSetupService>();
        services.AddScoped<BattleStateStore>();
        services.AddScoped<ShipStateBuilder>();
        services.AddScoped<ICombatResultSink, CombatResultSink>();
        services.TryAddScoped<ICombatNotifier, SilentCombatNotifier>();
        services.AddScoped<CombatCycleService>();
        services.AddScoped<CombatPlayService>();
        services.AddScoped<BattleLogLabeler>();
        services.AddScoped<TrainingStore>();
        services.AddScoped<ICombatFleets, CombatFleets>();
        services.AddScoped<ScenarioService>();
        services.AddScoped<CombatReferenceReadService>();
        services.AddScoped<FormationSwitcher>();
        services.AddScoped<ScenarioDriver>();
        services.AddScoped<TrainingKeeper>();
        services.AddScoped<TrainingService>();
        services.AddScoped<ScenarioCheckService>();
        services.AddCommand<GiveCombatOrdersCommand>();
        services.AddCommand<ReadyCombatCommand>();
        services.AddCommand<SwitchCombatFormationCommand>();
        services.AddCommand<SplitCombatHoldCommand>();
        services.AddCommand<ChangeCombatSquadronsCommand>();
        services.AddCommand<SaveCombatFormationCommand>();
        services.AddCommand<SaveCombatScenarioCommand>();
        services.AddCommand<ApplyCombatScenarioTemplateCommand>();
        services.AddCommand<CheckCombatScenarioCommand>();
        services.AddCommand<StartTrainingCommand>();
        services.AddCommand<RepeatTrainingCommand>();
        services.AddCommand<AbortTrainingCommand>();
        services.AddScoped<ICombatCycleService>(serviceProvider => serviceProvider.GetRequiredService<CombatCycleService>());
        services.AddScoped<IScheduledEventHandler, PhaseEndHandler>();
        services.AddScoped<IScheduledEventHandler, TrainingExpireHandler>();

        // One instance is the module and the port the fleet module calls. The fleet project does
        // not reference this one.
        services.AddScoped<CombatModule>();
        services.AddScoped<ICombatModule>(serviceProvider => serviceProvider.GetRequiredService<CombatModule>());
        services.AddScoped<IBattleStart>(serviceProvider => serviceProvider.GetRequiredService<CombatModule>());

        return services;
    }

    /// <summary>
    /// Maps the player endpoints of the module: the reads of the battles (task 00065).
    /// </summary>
    /// <param name="endpoints">The endpoint builder.</param>
    /// <returns>The same builder.</returns>
    public static IEndpointRouteBuilder MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        return CombatEndpoints.Map(endpoints);
    }

    /// <summary>
    /// Maps the target rules and the behaviors on the secured admin group.
    /// </summary>
    /// <param name="secured">The secured admin group.</param>
    /// <returns>The same group.</returns>
    public static RouteGroupBuilder MapAdminEndpoints(RouteGroupBuilder secured)
    {
        ArgumentNullException.ThrowIfNull(secured);

        return secured
            .MapAdminReference<CombatReferenceAdminService>(CombatReferenceAdminService.TargetRuleDescriptor)
            .MapAdminReference<CombatReferenceAdminService>(CombatReferenceAdminService.BehaviorDescriptor)
            .MapAdminReference<CombatReferenceAdminService>(CombatReferenceAdminService.ScenarioConditionDescriptor)
            .MapAdminReference<CombatReferenceAdminService>(CombatReferenceAdminService.ScenarioActionDescriptor)
            .MapAdminReference<CombatReferenceAdminService>(CombatReferenceAdminService.ScenarioTemplateDescriptor);
    }
}
