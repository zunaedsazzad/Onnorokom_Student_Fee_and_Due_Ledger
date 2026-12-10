using FeeLedger.Application.Common;
using FeeLedger.Application.Common.Abstractions;
using FeeLedger.Application.Common.Validation;
using FeeLedger.Domain.Common;
using FeeLedger.Domain.Programs;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace FeeLedger.Application.Features.Programs;

/// <summary><c>POST /programs</c> body: the program and all its courses in one request.</summary>
public sealed record CreateProgramRequest(string? Name, IReadOnlyList<CreateCourseItem>? Courses);

public sealed record CreateCourseItem(string? Name, decimal? Fee);

public sealed class CreateProgramRequestValidator : AbstractValidator<CreateProgramRequest>
{
    public CreateProgramRequestValidator()
    {
        RuleFor(x => x.Name)
            .Must(name => DisplayName.Normalize(name).Length > 0).WithMessage("Name is required.")
            .Must(name => DisplayName.Normalize(name).Length <= AcademicProgram.NameMaxLength)
            .WithMessage($"Name can be at most {AcademicProgram.NameMaxLength} characters.");

        RuleFor(x => x.Courses)
            .NotNull().WithMessage("Add at least one course.")
            .Must(c => c is null || c.Count > 0).WithMessage("Add at least one course.")
            .Must(c => c is null || c.Count <= AcademicProgram.MaxCourses)
            .WithMessage($"A program can have at most {AcademicProgram.MaxCourses} courses.");

        RuleForEach(x => x.Courses).ChildRules(course =>
        {
            course.RuleFor(c => c.Name)
                .Must(name => DisplayName.Normalize(name).Length > 0).WithMessage("Course name is required.")
                .Must(name => DisplayName.Normalize(name).Length <= Course.NameMaxLength)
                .WithMessage($"Course name can be at most {Course.NameMaxLength} characters.");
            course.RuleFor(c => c.Fee).NotNull().WithMessage("Fee is required.");
            course.RuleFor(c => c.Fee!.Value).FeeAmount().When(c => c.Fee is not null).OverridePropertyName("Fee");
        });

        // Course names are unique within the program, ignoring case and spacing (FR-PG-02).
        RuleFor(x => x.Courses).Custom((courses, context) =>
        {
            if (courses is null)
            {
                return;
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (var i = 0; i < courses.Count; i++)
            {
                var key = DisplayName.ComparisonKey(courses[i]?.Name);
                if (key.Length > 0 && !seen.Add(key))
                {
                    context.AddFailure($"Courses[{i}].Name",
                        $"Course \"{DisplayName.Normalize(courses[i]!.Name)}\" is already in this program.");
                }
            }
        });
    }
}

/// <summary>
/// Creates a program with all its courses in one insert: all or nothing (FR-PG-01). Program names
/// are unique ignoring case; the <c>lower(name)</c> unique index is the race-safe backstop.
/// </summary>
public sealed class CreateProgramHandler(IAppDbContext db, ICacheService cache, TimeProvider clock) : IHandler
{
    public async Task<ProgramResponse> HandleAsync(CreateProgramRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var name = DisplayName.Normalize(request.Name);
        var lowered = DisplayName.ComparisonKey(name);

        // EF translates only the culture-less ToLower() (to lower(name), the indexed expression).
#pragma warning disable CA1304, CA1311, CA1862
        if (await db.Programs.AnyAsync(p => p.Name.ToLower() == lowered, ct).ConfigureAwait(false))
#pragma warning restore CA1304, CA1311, CA1862
        {
            throw ProgramErrors.NameTaken(name);
        }

        var courses = (request.Courses ?? []).Select(c => (c.Name ?? string.Empty, (long)(c.Fee ?? 0))).ToList();
        var program = AcademicProgram.Create(name, courses, clock.GetUtcNow());
        db.Programs.Add(program);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);

        await cache.RemoveAsync(CacheKeys.Programs, ct).ConfigureAwait(false);
        return ProgramResponse.From(program);
    }
}
