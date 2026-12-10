using FeeLedger.Domain.Common;

namespace FeeLedger.Domain.Programs;

/// <summary>One fee change of a course: old fee, new fee and when (FR-PG-05). Append-only.</summary>
public sealed class CourseFeeChange : Entity
{
    private CourseFeeChange() { } // EF Core

    internal CourseFeeChange(Guid courseId, long oldFee, long newFee, DateTimeOffset changedAt)
    {
        CourseId = courseId;
        OldFee = oldFee;
        NewFee = newFee;
        ChangedAt = changedAt;
    }

    public Guid CourseId { get; private set; }

    public long OldFee { get; private set; }

    public long NewFee { get; private set; }

    public DateTimeOffset ChangedAt { get; private set; }
}
