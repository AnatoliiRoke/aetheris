using System.Text.Json;
using System.Text.Json.Serialization;

namespace Aetheris.Combat.Api;

/// <summary>
/// How the answers of the battles are written: the names are in the lower snake case, an empty field is
/// sent as null and never left out (task 00065).
/// </summary>
public static class CombatJson
{
    /// <summary>Gets the options of the answers.</summary>
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DictionaryKeyPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };
}
