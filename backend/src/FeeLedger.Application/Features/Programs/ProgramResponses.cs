using FeeLedger.Application.Common.Errors;
using FeeLedger.Domain.Programs;

namespace FeeLedger.Application.Features.Programs;

/// <summary>A program with its courses in entry order and their current fees (FR-PG-03).</summary>
public sealed record ProgramResponse(Guid Id, string Name, DateTimeOffset CreatedAt, IReadOnlyList<CourseResponse> Courses)
{
    public static ProgramResponse From(AcademicProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        return new(program.Id, program.Name, program.CreatedAt,
            program.Courses.OrderBy(c => c.Position).Select(CourseResponse.From).ToList());
    }
}

/// <summary>A course with its current fee in whole taka.</summary>
public sealed record CourseResponse(Guid Id, Guid ProgramId, string Name, long Fee, int Position, DateTimeOffset UpdatedAt)
{
    public static CourseResponse From(Course course)
    {
        ArgumentNullException.ThrowIfNull(course);
        return new(course.Id, course.ProgramId, course.Name, course.Fee, course.Position, course.UpdatedAt);
    }
}

/// <summary>One entry of a course's fee history (FR-PG-05).</summary>
public sealed record CourseFeeChangeResponse(Guid Id, long OldFee, long NewFee, DateTimeOffset ChangedAt);

public static class ProgramErrors
{
    public static ConflictException NameTaken(string? name) => ConflictException.ForField("name",
        name is null ? "A program with this name already exists." : $"A program named \"{name}\" already exists.",
        ErrorCodes.ProgramNameTaken);

    public static NotFoundException NotFound(Guid id) =>
        new($"Program {id} was not found.", ErrorCodes.ProgramNotFound);

    public static NotFoundException CourseNotFound(Guid id) =>
        new($"Course {id} was not found.", ErrorCodes.CourseNotFound);
}
