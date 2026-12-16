using LightPOS.Core.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace LightPOS.Data;

/// <summary>
/// One unit of work per scope. The first write opens a transaction; repositories flush inside it,
/// so that new rows get their ids, and <see cref="SaveChangesAsync"/> commits. Any failure rolls
/// the whole unit back and clears the change tracker (A3: the legacy wrapper committed even when
/// the block had thrown).
/// </summary>
public sealed class EfUnitOfWork(LightPosDbContext context) : IUnitOfWork, IAsyncDisposable, IDisposable
{
    private IDbContextTransaction? _transaction;

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            if (_transaction is not null) await _transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await RollbackAsync().ConfigureAwait(false);
            throw;
        }
        finally
        {
            await EndAsync().ConfigureAwait(false);
        }
    }

    // Disposing only rolls back an unfinished transaction; the context goes away with the scope, and
    // the scope may already have disposed it, so its change tracker is not touched here.
    public async ValueTask DisposeAsync()
    {
        if (_transaction is null) return;
        try { await _transaction.RollbackAsync().ConfigureAwait(false); }
        catch (InvalidOperationException) { }
        await _transaction.DisposeAsync().ConfigureAwait(false);
        _transaction = null;
    }

    /// <summary>
    /// The windows dispose their DI scope synchronously when they close; an unfinished unit is
    /// rolled back the same way as in <see cref="DisposeAsync"/>.
    /// </summary>
    public void Dispose()
    {
        if (_transaction is null) return;
        try { _transaction.Rollback(); }
        catch (InvalidOperationException) { }
        _transaction.Dispose();
        _transaction = null;
    }

    /// <summary>Writes pending changes inside the unit's transaction without committing.</summary>
    internal async Task FlushAsync(CancellationToken cancellationToken)
    {
        try
        {
            _transaction ??= await context.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await RollbackAsync().ConfigureAwait(false);
            throw;
        }
    }

    private async Task RollbackAsync()
    {
        if (_transaction is not null)
        {
            // Rollback must not hide the original error; a failed rollback leaves SQLite to undo
            // the transaction when the connection closes.
            try { await _transaction.RollbackAsync().ConfigureAwait(false); }
            catch (InvalidOperationException) { }
        }

        await EndAsync().ConfigureAwait(false);
    }

    private async Task EndAsync()
    {
        if (_transaction is not null)
        {
            await _transaction.DisposeAsync().ConfigureAwait(false);
            _transaction = null;
        }

        context.ChangeTracker.Clear();
    }
}
