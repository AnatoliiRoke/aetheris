using Aetheris.Combat.Services;
using Aetheris.Fleet.Abstractions;

namespace Aetheris.Combat;

/// <summary>
/// The implementation of <see cref="ICombatModule"/>.
/// </summary>
/// <remarks>
/// The module keeps tables of its own, so it works on the context of the request (task 00062).
/// </remarks>
public sealed class CombatModule : ICombatModule, IBattleStart
{
    private readonly CombatBootstrapService _bootstrap;
    private readonly BattleFactory _battles;

    /// <summary>
    /// Initializes a new instance of the <see cref="CombatModule"/> class.
    /// </summary>
    /// <param name="bootstrap">The preparation of the reference rows.</param>
    /// <param name="battles">Opens a battle and joins one.</param>
    public CombatModule(CombatBootstrapService bootstrap, BattleFactory battles)
    {
        ArgumentNullException.ThrowIfNull(bootstrap);
        ArgumentNullException.ThrowIfNull(battles);

        _bootstrap = bootstrap;
        _battles = battles;
    }

    /// <inheritdoc />
    public string ModuleName => "Combat";

    /// <inheritdoc />
    public Task EnsureAsync(CancellationToken cancellationToken = default) =>
        _bootstrap.EnsureAsync(cancellationToken);

    /// <inheritdoc />
    public Task<long> CreateBattleAsync(CreateBattleRequest request, CancellationToken cancellationToken = default) =>
        _battles.CreateAsync(request, cancellationToken);

    /// <inheritdoc />
    public Task<long?> FindBattleOfFleetAsync(long fleetId, CancellationToken cancellationToken = default) =>
        _battles.FindOfFleetAsync(fleetId, cancellationToken);

    /// <inheritdoc />
    public Task<bool> JoinBattleAsync(long battleId, long fleetId, BattleApproach? approach, CancellationToken cancellationToken = default) =>
        _battles.JoinAsync(battleId, fleetId, approach, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<ActiveBattlePlace>> FindActiveBattlesAsync(
        IReadOnlyCollection<long> fleetIds,
        CancellationToken cancellationToken) =>
        _battles.FindActiveAsync(fleetIds, cancellationToken);
}
