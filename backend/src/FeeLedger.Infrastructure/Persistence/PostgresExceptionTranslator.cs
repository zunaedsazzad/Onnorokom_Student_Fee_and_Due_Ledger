using FeeLedger.Application.Common.Errors;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FeeLedger.Infrastructure.Persistence;

/// <summary>
/// Translates PostgreSQL errors (raw or wrapped in <c>DbUpdateException</c>) into API errors so a
/// race that slips past a handler's pre-check still returns a clean 409/422, never a 500.
/// </summary>
internal sealed class PostgresExceptionTranslator : IExceptionTranslator
{
    public AppException? Translate(Exception exception)
    {
        if (exception is DbUpdateConcurrencyException)
        {
            return new ConflictException("Someone else changed this record at the same moment. Refresh and try again.",
                ErrorCodes.ConcurrentUpdate);
        }

        var pg = FindPostgresException(exception);
        if (pg is null)
        {
            return null;
        }

        var isMapped = ConstraintErrors.TryGet(pg.ConstraintName, out var mapped);

        return pg.SqlState switch
        {
            PostgresErrorCodes.UniqueViolation => isMapped
                ? mapped.Field is null
                    ? new ConflictException(mapped.Message, mapped.Code)
                    : ConflictException.ForField(mapped.Field, mapped.Message, mapped.Code)
                : new ConflictException("This record already exists.", ErrorCodes.Conflict),
            PostgresErrorCodes.CheckViolation => isMapped
                ? new BusinessRuleException(mapped.Message, mapped.Code)
                : new BusinessRuleException("The change was rejected because it breaks a data rule.",
                    ErrorCodes.BusinessRuleViolated),
            PostgresErrorCodes.ForeignKeyViolation => new BusinessRuleException(
                "A record this request refers to does not exist.", ErrorCodes.ReferenceNotFound),
            PostgresErrorCodes.DeadlockDetected or PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.LockNotAvailable =>
                new ConflictException("Another change to the same record happened at the same moment. Please try again.",
                    ErrorCodes.ConcurrentUpdate),
            _ => null,
        };
    }

    private static PostgresException? FindPostgresException(Exception? exception)
    {
        while (exception is not null)
        {
            if (exception is PostgresException pg)
            {
                return pg;
            }

            exception = exception.InnerException;
        }

        return null;
    }
}
