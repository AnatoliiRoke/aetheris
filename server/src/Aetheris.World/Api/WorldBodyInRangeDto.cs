namespace Aetheris.World.Api;

/// <summary>
/// A planet or an asteroid field near a point of the galaxy (task 00064).
/// </summary>
/// <param name="BodyId">The celestial object.</param>
/// <param name="ObjectClass">The class, one of <see cref="WorldObjectClasses"/>.</param>
/// <param name="X">The first axis in the galaxy.</param>
/// <param name="Y">The second axis in the galaxy.</param>
/// <param name="Z">The third axis in the galaxy.</param>
/// <param name="Radius">The radius of a planet, or zero for an asteroid field, which has no radius of its own.</param>
public sealed record WorldBodyInRangeDto(
    long BodyId,
    string ObjectClass,
    double X,
    double Y,
    double Z,
    double Radius);
