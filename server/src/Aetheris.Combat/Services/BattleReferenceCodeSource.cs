using Aetheris.Combat.Data;
using Aetheris.Fleet.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace Aetheris.Combat.Services;

/// <summary>
/// Gives the fleet module the codes of the behaviors and of the rules of the targets (task 00071).
/// Two small tables are read in two queries; an archived row is not offered.
/// </summary>
public sealed class BattleReferenceCodeSource : IBattleReferenceCodes
{
    private readonly CombatDbContext _dbContext;

    /// <summary>
    /// Initializes a new instance of the <see cref="BattleReferenceCodeSource"/> class.
    /// </summary>
    /// <param name="dbContext">The combat context.</param>
    public BattleReferenceCodeSource(CombatDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);

        _dbContext = dbContext;
    }

    /// <inheritdoc />
    public async Task<BattleReferenceCodes> GetAsync(CancellationToken cancellationToken)
    {
        List<BattleReferenceItem> behaviors = await _dbContext.Behaviors.AsNoTracking()
            .Where(entry => !entry.IsArchived)
            .OrderBy(entry => entry.SortOrder)
            .ThenBy(entry => entry.Id)
            .Select(entry => new BattleReferenceItem(entry.Code, entry.NameKey))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        List<BattleReferenceItem> rules = await _dbContext.TargetRules.AsNoTracking()
            .Where(entry => !entry.IsArchived)
            .OrderBy(entry => entry.SortOrder)
            .ThenBy(entry => entry.Id)
            .Select(entry => new BattleReferenceItem(entry.Code, entry.NameKey))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (behaviors.Count == 0 || rules.Count == 0)
        {
            throw new InvalidOperationException("The references of the battles have no behavior or no rule of the targets.");
        }

        return new BattleReferenceCodes(behaviors, rules);
    }
}
