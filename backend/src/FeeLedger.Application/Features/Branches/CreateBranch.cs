using FeeLedger.Application.Common;
using FeeLedger.Application.Common.Abstractions;
using FeeLedger.Application.Common.Errors;
using FeeLedger.Domain.Branches;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace FeeLedger.Application.Features.Branches;

/// <summary><c>POST /branches</c> body. <see cref="Code"/> is a string so "001" keeps its zeros.</summary>
public sealed record CreateBranchRequest(string? Name, string? Code);

public sealed class CreateBranchRequestValidator : AbstractValidator<CreateBranchRequest>
{
    public CreateBranchRequestValidator()
    {
        RuleFor(x => x.Name)
            .Must(name => Branch.NormalizeName(name).Length > 0).WithMessage("Name is required.")
            .Must(name => Branch.NormalizeName(name).Length <= Branch.NameMaxLength)
            .WithMessage($"Name can be at most {Branch.NameMaxLength} characters.");

        RuleFor(x => x.Code)
            .NotEmpty().WithMessage("Code is required.")
            .Must(code => BranchCode.TryParse(code, out _))
            .WithMessage("Code must be 3 digits from 001 to 999, e.g. 001.");
    }
}

/// <summary>
/// Creates a branch and its receipt counter in one transaction (FR-BR-01..03). Names are unique
/// ignoring case and extra spaces; codes are unique. The pre-checks give a friendly 409 and the
/// unique indexes are the race-safe backstop (same codes, see <c>ConstraintErrors</c>).
/// </summary>
public sealed class CreateBranchHandler(IAppDbContext db, ICacheService cache, TimeProvider clock) : IHandler
{
    public async Task<BranchResponse> HandleAsync(CreateBranchRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var name = Branch.NormalizeName(request.Name);
        if (!BranchCode.TryParse(request.Code, out var code))
        {
            throw new BadRequestException("Code must be 3 digits from 001 to 999.", ErrorCodes.ValidationFailed);
        }

        var lowered = name.ToLowerInvariant();
        // lower(name) = @lowered matches the ux_branches_name_lower index. EF translates only the
        // culture-less ToLower(); the analyzers' culture-aware suggestions cannot become SQL.
#pragma warning disable CA1304, CA1311, CA1862
        if (await db.Branches.AnyAsync(b => b.Name.ToLower() == lowered, ct).ConfigureAwait(false))
#pragma warning restore CA1304, CA1311, CA1862
        {
            throw BranchErrors.NameTaken(name);
        }

        if (await db.Branches.AnyAsync(b => b.Code == code.Value, ct).ConfigureAwait(false))
        {
            throw BranchErrors.CodeTaken(BranchCode.Format(code.Value));
        }

        var branch = Branch.Create(name, code.Value, clock.GetUtcNow());
        db.Branches.Add(branch);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);

        // After commit, so a reader can never re-cache the list from before this insert's commit
        // for longer than one request (see DECISIONS: cache invalidation).
        await cache.RemoveAsync(CacheKeys.Branches, ct).ConfigureAwait(false);
        return BranchResponse.From(branch);
    }
}

public static class BranchErrors
{
    public static ConflictException NameTaken(string? name) => ConflictException.ForField("name",
        name is null ? "A branch with this name already exists." : $"A branch named \"{name}\" already exists.",
        ErrorCodes.BranchNameTaken);

    public static ConflictException CodeTaken(string? code) => ConflictException.ForField("code",
        code is null ? "Another branch already uses this code." : $"Branch code {code} is already used by another branch.",
        ErrorCodes.BranchCodeTaken);

    public static NotFoundException NotFound(Guid id) =>
        new($"Branch {id} was not found.", ErrorCodes.BranchNotFound);
}
