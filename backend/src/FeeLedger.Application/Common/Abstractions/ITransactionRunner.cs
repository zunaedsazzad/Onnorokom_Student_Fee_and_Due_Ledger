namespace FeeLedger.Application.Common.Abstractions;

/// <summary>
/// Runs work inside one READ COMMITTED database transaction: commit on success, rollback on any
/// exception. Nested calls join the outer transaction.
/// </summary>
public interface ITransactionRunner
{
    Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken = default);
}
