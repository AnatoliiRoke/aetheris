namespace Aetheris.Combat.Services;

/// <summary>
/// The seed of a battle (task 00064): SplitMix64 of the battle identifier and the game time.
/// </summary>
public static class BattleSeed
{
    /// <summary>The golden-ratio constant of SplitMix64.</summary>
    public const ulong GoldenRatio = 0x9E3779B97F4A7C15UL;

    /// <summary>The first mix constant of SplitMix64.</summary>
    public const ulong FirstMix = 0xBF58476D1CE4E5B9UL;

    /// <summary>The second mix constant of SplitMix64.</summary>
    public const ulong SecondMix = 0x94D049BB133111EBUL;

    /// <summary>The first shift of SplitMix64.</summary>
    public const int FirstShift = 30;

    /// <summary>The second shift of SplitMix64.</summary>
    public const int SecondShift = 27;

    /// <summary>The third shift of SplitMix64.</summary>
    public const int ThirdShift = 31;

    /// <summary>
    /// Mixes a battle identifier with the unix seconds of a moment.
    /// </summary>
    /// <param name="battleId">The battle.</param>
    /// <param name="moment">The moment of game time.</param>
    /// <returns>The seed.</returns>
    public static long Mix(long battleId, DateTimeOffset moment)
    {
        ulong state = ((ulong)battleId * GoldenRatio) ^ (ulong)moment.ToUnixTimeSeconds();
        state = (state ^ (state >> FirstShift)) * FirstMix;
        state = (state ^ (state >> SecondShift)) * SecondMix;
        state ^= state >> ThirdShift;

        return (long)state;
    }
}
