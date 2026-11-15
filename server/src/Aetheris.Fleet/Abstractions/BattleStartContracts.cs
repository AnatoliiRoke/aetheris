namespace Aetheris.Fleet.Abstractions;

/// <summary>
/// Whether one player may attack another (task 00064).
/// </summary>
/// <param name="Allowed">Whether the attack is allowed.</param>
/// <param name="ReasonCode">The code of the refusal, or <see langword="null"/> when the attack is allowed.</param>
public sealed record AttackVerdict(bool Allowed, string? ReasonCode);

/// <summary>
/// The rules of an attack. Another implementation can add rating and clans later (task 00064).
/// </summary>
public interface IAttackRules
{
    /// <summary>
    /// Tells whether the attacker may attack the defender in a sector.
    /// </summary>
    /// <param name="attackerPlayerId">The attacker.</param>
    /// <param name="defenderPlayerId">The defender.</param>
    /// <param name="sectorId">The sector. The default rules do not read it.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The verdict.</returns>
    Task<AttackVerdict> CanAttackAsync(
        string attackerPlayerId,
        string defenderPlayerId,
        int sectorId,
        CancellationToken cancellationToken);
}

/// <summary>
/// A request to open a battle where two fleets meet (task 00064).
/// </summary>
/// <param name="AttackerFleetId">The fleet that attacks, or the fleet that holds the intercept stance.</param>
/// <param name="TargetFleetId">The fleet that is attacked.</param>
/// <param name="X">The first axis of the meeting, in the galaxy.</param>
/// <param name="Y">The second axis of the meeting, in the galaxy.</param>
/// <param name="Z">The third axis of the meeting, in the galaxy.</param>
/// <param name="SectorId">The sector of the meeting.</param>
/// <param name="ApproachX">The first axis of the direction the attacker flies in.</param>
/// <param name="ApproachY">The second axis of the direction the attacker flies in.</param>
/// <param name="ApproachZ">The third axis of the direction the attacker flies in.</param>
public sealed record CreateBattleRequest(
    long AttackerFleetId,
    long TargetFleetId,
    double X,
    double Y,
    double Z,
    int SectorId,
    double ApproachX,
    double ApproachY,
    double ApproachZ);

/// <summary>
/// The direction a fleet flies in when it joins a battle (task 00065). It decides the edge of the field the fleet enters at.
/// </summary>
/// <param name="X">The first axis of the direction.</param>
/// <param name="Y">The second axis of the direction.</param>
/// <param name="Z">The third axis of the direction.</param>
public sealed record BattleApproach(double X, double Y, double Z);

/// <summary>
/// An active battle a fleet is in (task 00064).
/// </summary>
/// <param name="BattleId">The battle.</param>
/// <param name="FleetId">The fleet.</param>
/// <param name="SectorId">The sector of the battle.</param>
/// <param name="X">The first axis of the battle in the galaxy.</param>
/// <param name="Y">The second axis of the battle in the galaxy.</param>
/// <param name="Z">The third axis of the battle in the galaxy.</param>
public sealed record ActiveBattlePlace(long BattleId, long FleetId, int SectorId, double X, double Y, double Z);

/// <summary>
/// Opens a battle and joins one. The fleet module calls this port and never the tables of combat.
/// </summary>
public interface IBattleStart
{
    /// <summary>
    /// Opens a battle, or joins one that already holds the target or stands within the join radius.
    /// </summary>
    /// <param name="request">The meeting.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The battle.</returns>
    Task<long> CreateBattleAsync(CreateBattleRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Finds the active battle of a fleet.
    /// </summary>
    /// <param name="fleetId">The fleet.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The battle, or <see langword="null"/> when the fleet is in none.</returns>
    Task<long?> FindBattleOfFleetAsync(long fleetId, CancellationToken cancellationToken);

    /// <summary>
    /// Joins a fleet to a battle as reinforcement.
    /// </summary>
    /// <param name="battleId">The battle.</param>
    /// <param name="fleetId">The fleet.</param>
    /// <param name="approach">The direction the fleet flies in, or <see langword="null"/> when it enters at the zone of its side.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns><see langword="true"/> when the fleet joined or was already in the battle.</returns>
    Task<bool> JoinBattleAsync(long battleId, long fleetId, BattleApproach? approach, CancellationToken cancellationToken);

    /// <summary>
    /// Finds the active battles of many fleets in one read, for the map.
    /// </summary>
    /// <param name="fleetIds">The fleets.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>One row per fleet that is in an active battle.</returns>
    Task<IReadOnlyList<ActiveBattlePlace>> FindActiveBattlesAsync(
        IReadOnlyCollection<long> fleetIds,
        CancellationToken cancellationToken);
}

/// <summary>
/// Stops the orders of a fleet because it entered a battle (task 00064).
/// </summary>
public interface IEngagementPause
{
    /// <summary>
    /// Marks the fleet as in combat, pauses its plan and cancels the events of its orders.
    /// </summary>
    /// <param name="fleetId">The fleet.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A task that completes when the fleet is paused.</returns>
    Task PauseForBattleAsync(long fleetId, CancellationToken cancellationToken);

    /// <summary>
    /// Brings a fleet out of a battle (task 00065): it stands where the battle was, and its plan stays
    /// paused, so the player gives it a command again. A fleet that no longer exists is skipped.
    /// </summary>
    /// <param name="fleetId">The fleet.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A task that completes when the changes are saved.</returns>
    Task ResumeAfterBattleAsync(long fleetId, CancellationToken cancellationToken);
}
