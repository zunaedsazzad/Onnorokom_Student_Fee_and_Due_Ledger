using FeeLedger.Application.Common;
using FeeLedger.Application.Common.Abstractions;
using FeeLedger.Application.Common.Validation;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace FeeLedger.Application.Features.Programs;

/// <summary><c>PATCH /courses/{id}</c> body.</summary>
public sealed record ChangeCourseFeeRequest(decimal? Fee);

public sealed class ChangeCourseFeeRequestValidator : AbstractValidator<ChangeCourseFeeRequest>
{
    public ChangeCourseFeeRequestValidator()
    {
        RuleFor(x => x.Fee).NotNull().WithMessage("Fee is required.");
        RuleFor(x => x.Fee!.Value).FeeAmount().When(x => x.Fee is not null).OverridePropertyName("Fee");
    }
}

/// <summary>
/// Changes a course's current fee and records old fee, new fee and time in the same transaction
/// (FR-PG-04/05). Saving the same fee is a no-op with no history row. Admitted students keep their
/// snapshotted fee (FR-PG-06). Two admins saving at once: the course's row version (xmin) makes the
/// second save fail with 409 <c>CONCURRENT_UPDATE</c> instead of writing history with a stale old fee.
/// </summary>
public sealed class ChangeCourseFeeHandler(IAppDbContext db, ICacheService cache, TimeProvider clock) : IHandler
{
    public async Task<CourseResponse> HandleAsync(Guid courseId, ChangeCourseFeeRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var course = await db.Courses.FirstOrDefaultAsync(c => c.Id == courseId, ct).ConfigureAwait(false)
            ?? throw ProgramErrors.CourseNotFound(courseId);

        var change = course.ChangeFee((long)request.Fee!.Value, clock.GetUtcNow());
        if (change is null)
        {
            return CourseResponse.From(course);
        }

        db.CourseFeeChanges.Add(change);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);

        await cache.RemoveAsync(CacheKeys.Programs, ct).ConfigureAwait(false);
        return CourseResponse.From(course);
    }
}

/// <summary><c>GET /courses/{id}/fee-history</c>, newest first (FR-PG-05).</summary>
public sealed class GetCourseFeeHistoryHandler(IAppDbContext db) : IHandler
{
    public async Task<List<CourseFeeChangeResponse>> HandleAsync(Guid courseId, CancellationToken ct)
    {
        if (!await db.Courses.AnyAsync(c => c.Id == courseId, ct).ConfigureAwait(false))
        {
            throw ProgramErrors.CourseNotFound(courseId);
        }

        return await db.CourseFeeChanges.AsNoTracking()
            .Where(h => h.CourseId == courseId)
            .OrderByDescending(h => h.ChangedAt).ThenByDescending(h => h.Id)
            .Select(h => new CourseFeeChangeResponse(h.Id, h.OldFee, h.NewFee, h.ChangedAt))
            .ToListAsync(ct).ConfigureAwait(false);
    }
}
