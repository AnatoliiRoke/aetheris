namespace Aetheris.World.Api;

/// <summary>
/// What a player sees, for a module that decides whether a fleet is visible (task 00064).
/// </summary>
/// <param name="SeesEverything">Whether the whole map is open.</param>
/// <param name="VisibleObjectIds">The celestial objects that are open.</param>
/// <param name="Circles">The radar ranges and the unexpired scans, in the coordinates of their sector.</param>
public sealed record PlayerSight(
    bool SeesEverything,
    IReadOnlySet<long> VisibleObjectIds,
    IReadOnlyList<SightCircle> Circles)
{
    /// <summary>
    /// Tells whether an object is open.
    /// </summary>
    /// <param name="objectId">The celestial object.</param>
    /// <returns><see langword="true"/> when the player sees it.</returns>
    public bool SeesObject(long objectId) => SeesEverything || VisibleObjectIds.Contains(objectId);
}

/// <summary>
/// A radar range or an unexpired scan, in the coordinates of its sector (task 00064).
/// </summary>
/// <param name="SectorId">The sector.</param>
/// <param name="X">The first axis inside the sector.</param>
/// <param name="Y">The second axis inside the sector.</param>
/// <param name="Z">The third axis inside the sector.</param>
/// <param name="Radius">The radius.</param>
public sealed record SightCircle(int SectorId, double X, double Y, double Z, double Radius);
