using Aetheris.World.Extraction;
using Aetheris.World.Generation;

namespace Aetheris.World.Api;

/// <summary>
/// The rule of processing an asteroid field as a pure count, for a module that only foresees a cycle and
/// changes nothing (the expected yield of an order of extraction in a flight plan).
/// </summary>
/// <remarks>
/// It is the same rule the world applies when a fleet really processes a field
/// (<see cref="IWorldModule.ExtractFromFieldAsync"/>), so the foreseen yield and the real one never part.
/// </remarks>
public static class FieldExtractionPreview
{
    /// <summary>
    /// Counts one processing cycle of a field without touching it.
    /// </summary>
    /// <param name="fieldMass">The mass left in the field.</param>
    /// <param name="composition">The shares of the composition of the field.</param>
    /// <param name="processingMass">The mass the modules process in the cycle.</param>
    /// <param name="freeHold">The free room of the holds, in tonnes.</param>
    /// <param name="weights">The weight of one unit of every resource, in tonnes.</param>
    /// <returns>The yield of the cycle and the mass left in the field.</returns>
    public static ExtractionResult Extract(
        long fieldMass,
        IReadOnlyList<CompositionDto> composition,
        long processingMass,
        long freeHold,
        IReadOnlyDictionary<int, decimal> weights)
    {
        ArgumentNullException.ThrowIfNull(composition);
        ArgumentNullException.ThrowIfNull(weights);

        List<ResourceShare> shares = [.. composition.OrderBy(share => share.Id).Select(share => new ResourceShare(share.ResourceId, share.Coefficient))];

        return FieldExtraction.Extract(
            Math.Max(0L, fieldMass),
            shares,
            Math.Max(0L, processingMass),
            Math.Max(0L, freeHold),
            weights);
    }
}
