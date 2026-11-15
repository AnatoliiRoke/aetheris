using Aetheris.Fleet.Api;
using Aetheris.Fleet.Services;

namespace Aetheris.Fleet;

/// <summary>
/// The public contract of the Fleet module (task 00038): the projects of the ships.
/// </summary>
/// <remarks>
/// Modules communicate only through public interfaces (documentation/tech/01, section 8). The
/// module reads the world, the bodies and the production through their contracts and keeps
/// its own tables.
/// </remarks>
public interface IFleetModule
{
    /// <summary>
    /// Gets the module name, used in logs and diagnostics.
    /// </summary>
    string ModuleName { get; }

    /// <summary>
    /// Prepares the module: writes the hull levels a shipyard opens when they are missing.
    /// A repeated call leaves a row that is already there.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>What was done.</returns>
    Task<FleetBootstrapResult> EnsureAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Loses a fleet for good: the fleet and every ship in it are gone, with the crew (task 00040).
    /// The battles of a later stage call this; there is no commander to lose yet.
    /// </summary>
    /// <param name="fleetId">The fleet.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A task that completes when the fleet is lost.</returns>
    Task LoseFleetAsync(long fleetId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads what the other modules need to know about the fleets of a player, for example the
    /// rating (task 00040). It only reads: the formula of the rating is not changed here.
    /// </summary>
    /// <param name="playerId">The player.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The number of the fleets and the ships, and what the ships cost.</returns>
    Task<FleetFacts> GetFleetFactsAsync(string playerId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Writes the end of a battle into the fleets (task 00066): the destroyed ships are gone with their crews, the
    /// survivors keep what is left of their hull, armor and parts, the holds and the debris are written, and a fleet
    /// without ships is gone. It joins the transaction of the caller.
    /// </summary>
    /// <param name="result">What is left of the ships, the holds and the salvage.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>What the battle did to every player.</returns>
    Task<BattleConsequences> ApplyBattleResultAsync(BattleResult result, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads fleets with their ships for a battle (task 00064): the owner, the name and the ships
    /// in two queries, whatever the number of the fleets. A fleet that does not exist is skipped.
    /// </summary>
    /// <param name="fleetIds">The fleets.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The fleets, in the order of their identifiers.</returns>
    Task<IReadOnlyList<BattleFleetDto>> GetBattleFleetsAsync(
        IReadOnlyCollection<long> fleetIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads ships with their fitted stacks for a battle (task 00064) in two queries, whatever the
    /// number of the ships. A ship that does not exist is skipped.
    /// </summary>
    /// <param name="shipIds">The ships.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The ships, in the order of their identifiers.</returns>
    Task<IReadOnlyList<BattleShipDto>> GetBattleShipsAsync(
        IReadOnlyCollection<long> shipIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads the battle formations of a fleet for a battle (task 00071): the default one applies on its
    /// own, and the others can be switched to. A formation that is not in step with the ships of the
    /// fleet is put right first, so the ships of every formation are the ships of the fleet.
    /// </summary>
    /// <param name="fleetId">The fleet.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The formations, in their order, or an empty list when the fleet does not exist.</returns>
    Task<IReadOnlyList<BattleFormationDto>> GetBattleFormationsAsync(
        long fleetId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads the holds of a fleet for a battle (task 00065): the room of the hold of every ship and the
    /// drones and rounds the fleet carries in all of them.
    /// </summary>
    /// <param name="fleetId">The fleet.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The holds.</returns>
    Task<BattleHoldDto> GetBattleHoldAsync(long fleetId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads the projects of a player that a training battle (task 00074) can take, each with the stacks of one whole ship and the room of its hold.
    /// </summary>
    /// <param name="playerId">The player.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The projects of the player, in the order of their identifiers.</returns>
    Task<IReadOnlyList<TrainingDesignDto>> GetTrainingDesignsAsync(string playerId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Writes a battle formation from the squadrons the player arranged in a battle (task 00065). The
    /// content is checked like any save of a formation; the fleet may be in the battle.
    /// </summary>
    /// <param name="fleetId">The fleet.</param>
    /// <param name="formationId">The formation that is overwritten.</param>
    /// <param name="input">The new content.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A task that completes when the formation is written.</returns>
    Task SaveBattleFormationAsync(
        long fleetId,
        long formationId,
        SaveBattleFormationInput input,
        CancellationToken cancellationToken = default);
}
