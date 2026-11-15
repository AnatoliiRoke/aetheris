namespace Aetheris.Fleet.Abstractions;

/// <summary>
/// One row of a reference of the battles that a battle formation may name: the neutral code and the key
/// of the name in the pack of the texts (task 00071).
/// </summary>
/// <param name="Code">The neutral code.</param>
/// <param name="NameKey">The key of the name in the texts.</param>
public sealed record BattleReferenceItem(string Code, string NameKey);

/// <summary>
/// The references of the battles that a battle formation may name (task 00071). The first row of each
/// reference is the one a new squadron gets.
/// </summary>
/// <param name="Behaviors">The behaviors a squadron may have.</param>
/// <param name="TargetRules">The rules of the targets a squadron may have.</param>
public sealed record BattleReferenceCodes(
    IReadOnlyList<BattleReferenceItem> Behaviors,
    IReadOnlyList<BattleReferenceItem> TargetRules)
{
    /// <summary>Gets the behavior a new squadron gets.</summary>
    public string DefaultBehaviorCode => Behaviors[0].Code;

    /// <summary>Gets the rule of the targets a new squadron gets.</summary>
    public string DefaultTargetRuleCode => TargetRules[0].Code;

    /// <summary>Tells whether a behavior with the code exists.</summary>
    /// <param name="code">The code.</param>
    /// <returns><see langword="true"/> when it exists.</returns>
    public bool HasBehavior(string code) => Behaviors.Any(item => string.Equals(item.Code, code, StringComparison.Ordinal));

    /// <summary>Tells whether a rule of the targets with the code exists.</summary>
    /// <param name="code">The code.</param>
    /// <returns><see langword="true"/> when it exists.</returns>
    public bool HasTargetRule(string code) => TargetRules.Any(item => string.Equals(item.Code, code, StringComparison.Ordinal));
}

/// <summary>
/// Gives the fleet module the codes of the references that the battle module keeps, so a formation
/// names a behavior or a rule that exists without a link between the tables of the two modules.
/// </summary>
public interface IBattleReferenceCodes
{
    /// <summary>
    /// Reads the codes of the behaviors and of the rules of the targets that are in use.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The codes.</returns>
    Task<BattleReferenceCodes> GetAsync(CancellationToken cancellationToken);
}
