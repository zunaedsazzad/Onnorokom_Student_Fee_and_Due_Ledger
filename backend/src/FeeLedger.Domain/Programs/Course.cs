using FeeLedger.Domain.Common;

namespace FeeLedger.Domain.Programs;

/// <summary>
/// A course inside a program with its <b>current</b> fee. Admission copies the fee onto the student
/// (a snapshot), so changing it here never touches admitted students (FR-PG-06, BR-03).
/// </summary>
public sealed class Course : Entity
{
    public const int NameMaxLength = 100;

    /// <summary>Upper bound for one course fee: 1 crore taka, far above any real fee.</summary>
    public const long MaxFee = 10_000_000;

    private Course() { } // EF Core

    public Guid ProgramId { get; private set; }

    public string Name { get; private set; } = null!;

    /// <summary>Whole taka (BR-01).</summary>
    public long Fee { get; private set; }

    /// <summary>0-based order within the program, as entered.</summary>
    public int Position { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    internal static Course Create(Guid programId, string name, long fee, int position, DateTimeOffset now)
    {
        var normalized = DisplayName.Normalize(name);
        if (normalized.Length is 0 or > NameMaxLength)
        {
            throw new DomainException($"Course name must be 1–{NameMaxLength} characters.");
        }

        EnsureValidFee(fee);
        return new Course
        {
            ProgramId = programId,
            Name = normalized,
            Fee = fee,
            Position = position,
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    /// <summary>
    /// Sets a new fee and returns the history row to store with it, or <c>null</c> when the fee is
    /// unchanged: a same-fee save is a no-op and leaves no history (FR-PG-04/05).
    /// </summary>
    public CourseFeeChange? ChangeFee(long newFee, DateTimeOffset now)
    {
        EnsureValidFee(newFee);
        if (newFee == Fee)
        {
            return null;
        }

        var change = new CourseFeeChange(Id, Fee, newFee, now);
        Fee = newFee;
        UpdatedAt = now;
        return change;
    }

    private static void EnsureValidFee(long fee)
    {
        if (fee is < 0 or > MaxFee)
        {
            throw new DomainException($"Fee must be between 0 and {MaxFee} taka.");
        }
    }
}
