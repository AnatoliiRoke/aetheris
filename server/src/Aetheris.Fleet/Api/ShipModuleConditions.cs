namespace Aetheris.Fleet.Api;

/// <summary>
/// The conditions of a part on a ship. They are logical codes, not numbers of the balance.
/// </summary>
public static class ShipModuleConditions
{
    /// <summary>The part is whole.</summary>
    public const string Intact = "intact";

    /// <summary>The part is damaged. The battles of a later task set this.</summary>
    public const string Damaged = "damaged";

    /// <summary>The part is destroyed. The battles of a later task set this.</summary>
    public const string Destroyed = "destroyed";
}
