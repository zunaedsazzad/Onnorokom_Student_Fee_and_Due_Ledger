using FeeLedger.Application.Common;
using FeeLedger.Application.Common.Abstractions;
using FeeLedger.Application.Common.Errors;
using FeeLedger.Application.Common.Validation;
using FeeLedger.Application.Features.Branches;
using FeeLedger.Application.Features.Programs;
using FeeLedger.Domain.Common;
using FeeLedger.Domain.Programs;
using FeeLedger.Domain.Students;
using FeeLedger.Domain.Time;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace FeeLedger.Application.Features.Students;

/// <summary>
/// <c>POST /students</c> body. <see cref="BranchId"/> is the branch picked in the top dropdown: the
/// student's admission branch. <see cref="DiscountPercent"/> is a <c>decimal</c> so 12.345 gets a
/// field error instead of a silent rounding.
/// </summary>
public sealed record AdmitStudentRequest(
    string? Name,
    string? Mobile,
    Guid? ProgramId,
    IReadOnlyList<Guid>? CourseIds,
    decimal? DiscountPercent,
    Guid? BranchId);

public sealed class AdmitStudentRequestValidator : AbstractValidator<AdmitStudentRequest>
{
    public AdmitStudentRequestValidator()
    {
        RuleFor(x => x.Name)
            .Must(name => DisplayName.Normalize(name).Length > 0).WithMessage("Name is required.")
            .Must(name => DisplayName.Normalize(name).Length <= Student.NameMaxLength)
            .WithMessage($"Name can be at most {Student.NameMaxLength} characters.");

        RuleFor(x => x.Mobile)
            .NotEmpty().WithMessage("Mobile is required.")
            .BangladeshiMobile().When(x => !string.IsNullOrWhiteSpace(x.Mobile), ApplyConditionTo.CurrentValidator);

        RuleFor(x => x.ProgramId)
            .Must(id => id is not null && id != Guid.Empty).WithMessage("Choose a program.");

        RuleFor(x => x.BranchId)
            .Must(id => id is not null && id != Guid.Empty).WithMessage("Choose a branch first.");

        RuleFor(x => x.CourseIds)
            .Must(ids => ids is { Count: > 0 }).WithMessage("Choose at least one course.")
            .Must(ids => ids is null || ids.Count <= AcademicProgram.MaxCourses)
            .WithMessage($"A student can take at most {AcademicProgram.MaxCourses} courses.");

        RuleFor(x => x.CourseIds).Custom((ids, context) =>
        {
            if (ids is null)
            {
                return;
            }

            var seen = new HashSet<Guid>();
            for (var i = 0; i < ids.Count; i++)
            {
                if (ids[i] == Guid.Empty)
                {
                    context.AddFailure($"CourseIds[{i}]", "This course id is not valid.");
                }
                else if (!seen.Add(ids[i]))
                {
                    context.AddFailure($"CourseIds[{i}]", "This course is chosen more than once.");
                }
            }
        });

        RuleFor(x => x.DiscountPercent).NotNull().WithMessage("Discount is required (use 0 for none).");
        RuleFor(x => x.DiscountPercent!.Value)
            .InclusiveBetween(0, 100).WithMessage("Discount must be between 0 and 100.")
            .MaxTwoDecimals()
            .When(x => x.DiscountPercent is not null)
            .OverridePropertyName("DiscountPercent");
    }
}

/// <summary>
/// Admits a student (FR-AD-01..09). Checks run in a fixed order so the client always gets the most
/// useful error: shape (400, validator) → existence (404 branch, program, course) → membership
/// (422 <c>COURSE_NOT_IN_PROGRAM</c>). Current course fees are read and copied onto the student in
/// the same transaction that takes the registration serial (FR-AD-04). A mobile number already used
/// in the program is a warning, not an error: siblings share a guardian's phone (FR-AD-08).
/// </summary>
public sealed class AdmitStudentHandler(
    IAppDbContext db,
    ITransactionRunner transactions,
    IRegistrationSerialAllocator serials,
    TimeProvider clock) : IHandler
{
    private const int MaxNamesInWarning = 3;

    public Task<AdmissionResponse> HandleAsync(AdmitStudentRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        return transactions.ExecuteAsync(innerCt => AdmitAsync(request, innerCt), ct);
    }

    private async Task<AdmissionResponse> AdmitAsync(AdmitStudentRequest request, CancellationToken ct)
    {
        var branchId = request.BranchId!.Value;
        var programId = request.ProgramId!.Value;
        var courseIds = request.CourseIds!;
        MobileNumber.TryNormalize(request.Mobile, out var mobile);

        var branch = await db.Branches.AsNoTracking()
            .Where(b => b.Id == branchId)
            .Select(b => new { b.Name, b.Code })
            .FirstOrDefaultAsync(ct).ConfigureAwait(false)
            ?? throw BranchErrors.NotFound(branchId);

        var program = await db.Programs.AsNoTracking().Include(p => p.Courses)
            .FirstOrDefaultAsync(p => p.Id == programId, ct).ConfigureAwait(false)
            ?? throw ProgramErrors.NotFound(programId);

        await EnsureCoursesBelongAsync(program, courseIds, ct).ConfigureAwait(false);

        var warnings = await DuplicateMobileWarningsAsync(programId, mobile!, ct).ConfigureAwait(false);

        var now = clock.GetUtcNow();
        var year = DhakaTime.ToDhaka(now).Year;
        var serial = await serials.NextAsync(branchId, year, ct).ConfigureAwait(false);
        var registrationNo = RegistrationNumber.Format(branch.Code, year, serial);

        var student = Student.Admit(registrationNo, request.Name!, mobile!, program, courseIds, branchId,
            request.DiscountPercent!.Value, now);
        db.Students.Add(student);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);

        return new AdmissionResponse(StudentResponse.From(student, program.Name, branch.Name), warnings);
    }

    /// <summary>404 for an id that is no course at all; 422 for a course of another program.</summary>
    private async Task EnsureCoursesBelongAsync(AcademicProgram program, IReadOnlyList<Guid> courseIds, CancellationToken ct)
    {
        var inProgram = program.Courses.Select(c => c.Id).ToHashSet();
        var foreign = courseIds.Where(id => !inProgram.Contains(id)).ToList();
        if (foreign.Count == 0)
        {
            return;
        }

        var existing = await db.Courses.AsNoTracking()
            .Where(c => foreign.Contains(c.Id))
            .Select(c => c.Id)
            .ToListAsync(ct).ConfigureAwait(false);
        var missing = foreign.FirstOrDefault(id => !existing.Contains(id));
        if (missing != Guid.Empty)
        {
            throw ProgramErrors.CourseNotFound(missing);
        }

        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        for (var i = 0; i < courseIds.Count; i++)
        {
            if (!inProgram.Contains(courseIds[i]))
            {
                errors[$"courseIds[{i}]"] = [$"This course is not part of {program.Name}."];
            }
        }

        throw new BusinessRuleException(
            $"{errors.Count} chosen course(s) are not part of {program.Name}.", ErrorCodes.CourseNotInProgram, errors);
    }

    private async Task<List<WarningResponse>> DuplicateMobileWarningsAsync(Guid programId, string mobile, CancellationToken ct)
    {
        var matches = await db.Students.AsNoTracking()
            .Where(s => s.ProgramId == programId && s.Mobile == mobile)
            .OrderBy(s => s.AdmittedAt)
            .Select(s => new { s.Name, s.RegistrationNo })
            .Take(MaxNamesInWarning + 1)
            .ToListAsync(ct).ConfigureAwait(false);
        if (matches.Count == 0)
        {
            return [];
        }

        var names = string.Join(", ", matches.Take(MaxNamesInWarning).Select(m => $"{m.Name} ({m.RegistrationNo})"));
        if (matches.Count > MaxNamesInWarning)
        {
            names += " and others";
        }

        return
        [
            new(ErrorCodes.DuplicateMobileInProgram,
                $"Mobile {mobile} is already used in this program by {names}. The student was admitted anyway; check this is not a duplicate."),
        ];
    }
}

/// <summary><c>GET /students/{id}</c>: the fee snapshot and balance. P5 adds payments and reversals.</summary>
public sealed class GetStudentHandler(IAppDbContext db) : IHandler
{
    public async Task<StudentResponse> HandleAsync(Guid id, CancellationToken ct)
    {
        var student = await db.Students.AsNoTracking().Include(s => s.Courses)
            .FirstOrDefaultAsync(s => s.Id == id, ct).ConfigureAwait(false)
            ?? throw StudentErrors.NotFound(id);

        var programName = await db.Programs.Where(p => p.Id == student.ProgramId).Select(p => p.Name)
            .FirstAsync(ct).ConfigureAwait(false);
        var branchName = await db.Branches.Where(b => b.Id == student.AdmissionBranchId).Select(b => b.Name)
            .FirstAsync(ct).ConfigureAwait(false);
        return StudentResponse.From(student, programName, branchName);
    }
}
