using FeeLedger.Application.Common.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace FeeLedger.Infrastructure.Persistence;

/// <summary>
/// One upsert both creates the year's counter and increments it. Concurrent admissions at the same
/// branch queue on the row lock until the first transaction ends; a rollback undoes the increment,
/// so no serial is skipped. Past 99,999 the CHECK constraint fails and the translator returns 422
/// <c>REGISTRATION_SERIES_EXHAUSTED</c>.
/// </summary>
internal sealed class RegistrationSerialAllocator(FeeLedgerDbContext db) : IRegistrationSerialAllocator
{
    public async Task<int> NextAsync(Guid branchId, int year, CancellationToken cancellationToken)
    {
        if (db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Registration serials must be taken inside the admission transaction.");
        }

        var serials = await db.Database.SqlQuery<int>($"""
            INSERT INTO branch_registration_counters (branch_id, year, last_serial)
            VALUES ({branchId}, {(short)year}, 1)
            ON CONFLICT (branch_id, year)
            DO UPDATE SET last_serial = branch_registration_counters.last_serial + 1
            RETURNING last_serial AS "Value"
            """).ToListAsync(cancellationToken).ConfigureAwait(false);
        return serials.Single();
    }
}
