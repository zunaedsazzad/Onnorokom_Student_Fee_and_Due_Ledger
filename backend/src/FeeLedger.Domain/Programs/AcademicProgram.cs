using FeeLedger.Domain.Common;

namespace FeeLedger.Domain.Programs;

/// <summary>
/// A program such as "HSC 2027 Academic Batch" with its courses (FR-PG-01). Named
/// <c>AcademicProgram</c> because <c>Program</c> clashes with ASP.NET's entry point.
/// </summary>
public sealed class AcademicProgram : Entity
{
    public const int NameMaxLength = 150;
    public const int MaxCourses = 50;

    private readonly List<Course> _courses = [];

    private AcademicProgram() { } // EF Core

    public string Name { get; private set; } = null!;

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>In the order they were entered (<see cref="Course.Position"/>).</summary>
    public IReadOnlyList<Course> Courses => _courses;

    /// <summary>
    /// Builds the program and all its courses, or nothing (FR-PG-01/02): at least one and at most
    /// <see cref="MaxCourses"/> courses, course names unique within the program ignoring case and
    /// spacing, fees whole taka from 0 to <see cref="Course.MaxFee"/>.
    /// </summary>
    public static AcademicProgram Create(string name, IReadOnlyList<(string Name, long Fee)> courses, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(courses);
        var normalized = DisplayName.Normalize(name);
        if (normalized.Length is 0 or > NameMaxLength)
        {
            throw new DomainException($"Program name must be 1–{NameMaxLength} characters.");
        }

        if (courses.Count is 0 or > MaxCourses)
        {
            throw new DomainException($"A program needs 1–{MaxCourses} courses.");
        }

        var program = new AcademicProgram { Name = normalized, CreatedAt = now };
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < courses.Count; i++)
        {
            var course = Course.Create(program.Id, courses[i].Name, courses[i].Fee, i, now);
            if (!seen.Add(DisplayName.ComparisonKey(course.Name)))
            {
                throw new DomainException($"Course \"{course.Name}\" appears more than once.");
            }

            program._courses.Add(course);
        }

        return program;
    }
}
