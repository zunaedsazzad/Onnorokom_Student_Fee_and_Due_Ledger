using FeeLedger.Domain.Branches;
using FeeLedger.Domain.Programs;
using Microsoft.EntityFrameworkCore;

namespace FeeLedger.Application.Common.Abstractions;

/// <summary>
/// The application's view of the database. Feature phases add <c>DbSet</c> properties here.
/// Row locks and receipt-counter SQL are deliberately not exposed: they live behind dedicated
/// ports in Infrastructure so the locking rules sit in exactly one place.
/// </summary>
public interface IAppDbContext
{
    DbSet<Branch> Branches { get; }

    DbSet<AcademicProgram> Programs { get; }

    DbSet<Course> Courses { get; }

    DbSet<CourseFeeChange> CourseFeeChanges { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
