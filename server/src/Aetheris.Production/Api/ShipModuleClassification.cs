namespace Aetheris.Production.Api;

/// <summary>
/// What a module of the catalog is, read from its numbers (task 00066). The battle and the repair of a ship read the
/// same answer, so the armor a battle counts is the armor a repair prices.
/// </summary>
public static class ShipModuleClassification
{
    /// <summary>
    /// Reads the amount of a characteristic of a module by its kind.
    /// </summary>
    /// <param name="part">The module.</param>
    /// <param name="kind">One of <see cref="CharacteristicKinds"/>.</param>
    /// <returns>The amount, or zero when the module has no such characteristic.</returns>
    public static decimal FactOf(ShipModuleDto part, string kind)
    {
        ArgumentNullException.ThrowIfNull(part);

        IReadOnlyList<ShipModuleFactDto>? facts = part.Facts;

        if (facts is null)
        {
            return 0m;
        }

        for (int i = 0; i < facts.Count; i++)
        {
            if (string.Equals(facts[i].Kind, kind, StringComparison.Ordinal))
            {
                return facts[i].Amount;
            }
        }

        return 0m;
    }

    /// <summary>
    /// Tells whether a module is a bare plate: it has integrity and does nothing else, so its integrity is armor.
    /// </summary>
    /// <param name="part">The module.</param>
    /// <returns><see langword="true"/> when the module is armor.</returns>
    public static bool IsArmorPlate(ShipModuleDto part)
    {
        ArgumentNullException.ThrowIfNull(part);

        return part.Integrity > 0m
            && part.Component is null
            && string.IsNullOrEmpty(part.DamageKind)
            && part.Accuracy is not { Count: > 0 }
            && part.Damage == 0m
            && part.Rate == 0m
            && part.LauncherSize == 0m
            && part.Magazine == 0m
            && part.ShieldCapacity == 0m
            && part.ShieldRestore == 0m
            && part.Power == 0m
            && part.EnergyUse == 0m
            && part.CargoCapacity == 0m
            && FactOf(part, CharacteristicKinds.Detection) == 0m
            && FactOf(part, CharacteristicKinds.Speed) == 0m
            && FactOf(part, CharacteristicKinds.Missiles) == 0m
            && FactOf(part, CharacteristicKinds.RepairSpeed) == 0m;
    }
}
