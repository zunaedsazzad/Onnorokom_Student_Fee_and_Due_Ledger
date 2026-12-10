using FeeLedger.Domain.Common;

namespace FeeLedger.Domain.Students;

/// <summary>
/// One course a student enrolled in, with the course name and fee <b>copied at admission</b>.
/// Later fee changes on the course never reach this row (FR-AD-04, FR-PG-06, BR-03).
/// </summary>
public sealed class StudentCourse : Entity
{
    private StudentCourse() { } // EF Core

    internal StudentCourse(Guid studentId, Guid courseId, int position, string courseName, long fee, long discount)
    {
        StudentId = studentId;
        CourseId = courseId;
        Position = position;
        CourseName = courseName;
        Fee = fee;
        Discount = discount;
        Payable = fee - discount;
    }

    public Guid StudentId { get; private set; }

    public Guid CourseId { get; private set; }

    /// <summary>0-based, in the program's course order.</summary>
    public int Position { get; private set; }

    public string CourseName { get; private set; } = null!;

    public long Fee { get; private set; }

    /// <summary>This course's share of the student's total discount (BR-06).</summary>
    public long Discount { get; private set; }

    public long Payable { get; private set; }
}
