using System.IO.Compression;
using System.Text;
using Aetheris.Combat.Data;
using Aetheris.Combat.Data.Entities;
using Aetheris.Combat.Engine;
using Microsoft.EntityFrameworkCore;

namespace Aetheris.Combat.Services;

/// <summary>
/// Keeps the state of a battle at the start of every cycle (task 00065). The document is the one the
/// engine writes and reads, compressed, so a segment can be counted again from its start.
/// </summary>
public sealed class BattleStateStore
{
    private readonly CombatDbContext _dbContext;

    /// <summary>
    /// Initializes a new instance of the <see cref="BattleStateStore"/> class.
    /// </summary>
    /// <param name="dbContext">The combat context.</param>
    public BattleStateStore(CombatDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);

        _dbContext = dbContext;
    }

    /// <summary>
    /// Compresses a state into the bytes the table keeps.
    /// </summary>
    /// <param name="state">The state.</param>
    /// <returns>The bytes.</returns>
    public static byte[] Pack(BattleState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        byte[] raw = Encoding.UTF8.GetBytes(BattleJson.WriteState(state));
        using MemoryStream output = new();

        using (BrotliStream compressor = new(output, CompressionLevel.Fastest, leaveOpen: true))
        {
            compressor.Write(raw, 0, raw.Length);
        }

        return output.ToArray();
    }

    /// <summary>
    /// Reads a state from the bytes the table keeps.
    /// </summary>
    /// <param name="packed">The bytes.</param>
    /// <returns>The state.</returns>
    public static BattleState Unpack(byte[] packed)
    {
        ArgumentNullException.ThrowIfNull(packed);

        using MemoryStream input = new(packed);
        using BrotliStream decompressor = new(input, CompressionMode.Decompress);
        using MemoryStream output = new();
        decompressor.CopyTo(output);

        return BattleJson.ReadState(Encoding.UTF8.GetString(output.ToArray()));
    }

    /// <summary>
    /// Writes the state of a cycle. A state that is already kept for the cycle is replaced.
    /// </summary>
    /// <param name="battleId">The battle.</param>
    /// <param name="cycle">The cycle.</param>
    /// <param name="state">The state at the start of the cycle.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A task that completes when the state is staged.</returns>
    public async Task WriteAsync(long battleId, int cycle, BattleState state, CancellationToken cancellationToken)
    {
        CombatStateEntity? kept = await _dbContext.States
            .SingleOrDefaultAsync(entry => entry.BattleId == battleId && entry.Cycle == cycle, cancellationToken)
            .ConfigureAwait(false);

        if (kept is null)
        {
            _dbContext.States.Add(new CombatStateEntity { BattleId = battleId, Cycle = cycle, StateCompressed = Pack(state) });
        }
        else
        {
            kept.StateCompressed = Pack(state);
        }
    }

    /// <summary>
    /// Reads the state of a cycle.
    /// </summary>
    /// <param name="battleId">The battle.</param>
    /// <param name="cycle">The cycle.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The state, or <see langword="null"/> when the cycle has none.</returns>
    public async Task<BattleState?> ReadAsync(long battleId, int cycle, CancellationToken cancellationToken)
    {
        byte[]? packed = await _dbContext.States.AsNoTracking()
            .Where(entry => entry.BattleId == battleId && entry.Cycle == cycle)
            .Select(entry => entry.StateCompressed)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return packed is null ? null : Unpack(packed);
    }
}
