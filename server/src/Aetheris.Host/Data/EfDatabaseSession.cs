using System.Data.Common;
using Aetheris.Core.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

namespace Aetheris.Host.Data;

/// <summary>
/// The connection and the transaction of the request, owned by <see cref="AetherisDbContext"/>.
/// </summary>
/// <remarks>
/// The command pipeline and the scheduler begin their transactions on the main context. The
/// database contexts of the modules use the same connection and join that transaction, so
/// a request commits or rolls back as one.
/// </remarks>
public sealed class EfDatabaseSession : IDatabaseSession
{
    private readonly AetherisDbContext _dbContext;
    private readonly ILogger<EfDatabaseSession> _logger;
    private readonly List<Func<Task>> _afterCommit = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="EfDatabaseSession"/> class.
    /// </summary>
    /// <param name="dbContext">The main database context of the request.</param>
    /// <param name="logger">The log of the session.</param>
    public EfDatabaseSession(AetherisDbContext dbContext, ILogger<EfDatabaseSession> logger)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(logger);

        _dbContext = dbContext;
        _logger = logger;
    }

    /// <inheritdoc />
    public DbConnection Connection => _dbContext.Database.GetDbConnection();

    /// <inheritdoc />
    public DbTransaction? CurrentTransaction => _dbContext.Database.CurrentTransaction?.GetDbTransaction();

    /// <inheritdoc />
    public async Task<IDatabaseTransaction> BeginTransactionAsync(CancellationToken cancellationToken)
    {
        IDbContextTransaction transaction = await _dbContext.Database
            .BeginTransactionAsync(cancellationToken)
            .ConfigureAwait(false);

        _afterCommit.Clear();

        return new Transaction(this, transaction);
    }

    /// <inheritdoc />
    public void OnCommitted(Func<Task> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        _afterCommit.Add(action);
    }

    private async Task RunAfterCommitAsync()
    {
        Func<Task>[] work = [.. _afterCommit];
        _afterCommit.Clear();

        foreach (Func<Task> action in work)
        {
            try
            {
                await action().ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                // The change is committed; a failed message must not turn it into an error of the request.
                _logger.LogWarning(exception, "Work registered for after the commit failed.");
            }
        }
    }

    private sealed class Transaction : IDatabaseTransaction
    {
        private readonly EfDatabaseSession _session;
        private readonly IDbContextTransaction _transaction;

        public Transaction(EfDatabaseSession session, IDbContextTransaction transaction)
        {
            _session = session;
            _transaction = transaction;
        }

        public async Task CommitAsync(CancellationToken cancellationToken)
        {
            await _transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            await _session.RunAfterCommitAsync().ConfigureAwait(false);
        }

        public ValueTask DisposeAsync()
        {
            // A transaction that ends without a commit drops the work it registered.
            _session._afterCommit.Clear();

            return _transaction.DisposeAsync();
        }
    }
}
