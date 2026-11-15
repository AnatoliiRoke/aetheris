using Aetheris.Core.Errors;
using Aetheris.Fleet.Abstractions;
using Aetheris.Fleet.Api;
using Aetheris.Fleet.Data.Entities;

namespace Aetheris.Fleet.Services;

/// <summary>
/// Checks the content a player writes into a battle formation (task 00071). It holds no state and
/// reads no database: the caller brings the ships of the fleet, the codes of the references and the limit.
/// </summary>
public static class BattleFormationValidator
{
    /// <summary>The longest name of a formation or of a squadron, as the column holds it.</summary>
    public const int NameMaxLength = 40;

    /// <summary>The share of a stock that is the whole of it.</summary>
    private const decimal WholeShare = 1m;

    /// <summary>The digits a share is rounded to before the shares of a stock are added, so a float does not cross one by a rounding error.</summary>
    private const int ShareDigits = 6;

    /// <summary>
    /// Cleans a name: the spaces around it go, and it must not be longer than the column.
    /// </summary>
    /// <param name="name">The name as it came.</param>
    /// <param name="allowEmpty">Whether an empty name is allowed: a saved formation or squadron may stay unnamed, and the client shows the text of the language of the player for it.</param>
    /// <returns>The clean name.</returns>
    /// <exception cref="GameException">The name is too long, or empty where it must not be.</exception>
    public static string CleanName(string? name, bool allowEmpty = false)
    {
        string clean = (name ?? string.Empty).Trim();

        if ((clean.Length == 0 && !allowEmpty) || clean.Length > NameMaxLength)
        {
            throw new GameException(FleetErrorCodes.FormationInvalid, "The name of a formation or of a squadron is empty or too long.");
        }

        return clean;
    }

    /// <summary>
    /// Checks a save and returns it with clean names.
    /// </summary>
    /// <param name="input">What the player wrote.</param>
    /// <param name="fleetShipIds">The ships of the fleet. Every one of them must be in exactly one squadron.</param>
    /// <param name="codes">The codes of the behaviors and of the rules of the targets that exist.</param>
    /// <param name="squadronMax">How many squadrons a formation may have.</param>
    /// <returns>The content to store.</returns>
    /// <exception cref="GameException">The content breaks a rule of the formation.</exception>
    public static SaveBattleFormationInput Validate(
        SaveBattleFormationInput input,
        IReadOnlyCollection<long> fleetShipIds,
        BattleReferenceCodes codes,
        int squadronMax)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(fleetShipIds);
        ArgumentNullException.ThrowIfNull(codes);

        string name = CleanName(input.Name, allowEmpty: true);
        IReadOnlyList<BattleSquadronInput> squadrons = input.Squadrons ?? [];

        if (squadrons.Count == 0 || squadrons.Count > squadronMax)
        {
            throw new GameException(FleetErrorCodes.FormationInvalid, "A formation has at least one squadron and not more than the settings allow.");
        }

        HashSet<long> known = [.. fleetShipIds];
        HashSet<long> placed = [];
        Dictionary<(string Kind, int PartTypeId), decimal> totals = [];
        List<BattleSquadronInput> clean = [];

        foreach (BattleSquadronInput squadron in squadrons)
        {
            string behavior = squadron.BehaviorCode ?? string.Empty;
            string rule = squadron.TargetRuleCode ?? string.Empty;

            if (!codes.HasBehavior(behavior) || !codes.HasTargetRule(rule))
            {
                throw new GameException(FleetErrorCodes.FormationInvalid, "A behavior or a rule of the targets does not exist.");
            }

            if (!InUnit(squadron.DeployX) || !InUnit(squadron.DeployY))
            {
                throw new GameException(FleetErrorCodes.FormationInvalid, "The place of a squadron is outside of the deployment zone.");
            }

            if (fleetShipIds.Count > 0 && (squadron.ShipIds is null || squadron.ShipIds.Count == 0))
            {
                throw new GameException(FleetErrorCodes.FormationInvalid, "A squadron of a fleet that has ships holds at least one ship.");
            }

            foreach (long shipId in squadron.ShipIds ?? [])
            {
                if (!known.Contains(shipId))
                {
                    throw new GameException(FleetErrorCodes.FormationInvalid, "A ship of a squadron is not a ship of the fleet.");
                }

                if (!placed.Add(shipId))
                {
                    throw new GameException(FleetErrorCodes.FormationShipDuplicate, "A ship is in two squadrons of the formation.");
                }
            }

            HashSet<(string Kind, int PartTypeId)> ofSquadron = [];

            foreach (BattleHoldShareDto share in squadron.HoldShares ?? [])
            {
                if (!BattleHoldKinds.All.Contains(share.Kind, StringComparer.Ordinal)
                    || share.PartTypeId <= 0
                    || !InUnit(share.Share)
                    || !ofSquadron.Add((share.Kind, share.PartTypeId)))
                {
                    throw new GameException(FleetErrorCodes.FormationInvalid, "A share of the hold is wrong.");
                }

                (string, int) key = (share.Kind, share.PartTypeId);
                totals[key] = totals.GetValueOrDefault(key) + Math.Round((decimal)share.Share, ShareDigits);

                if (totals[key] > WholeShare)
                {
                    throw new GameException(FleetErrorCodes.FormationShareOver, "The shares of a kind of the stock add up to more than the whole stock.");
                }
            }

            clean.Add(squadron with { Name = CleanName(squadron.Name, allowEmpty: true) });
        }

        if (known.Any(shipId => !placed.Contains(shipId)))
        {
            throw new GameException(FleetErrorCodes.FormationShipMissing, "A ship of the fleet is in no squadron of the formation.");
        }

        return new SaveBattleFormationInput(name, clean);
    }

    private static bool InUnit(float value) => float.IsFinite(value) && value >= 0f && value <= 1f;
}
