using FeeLedger.Application.Common;
using FeeLedger.Application.Common.Abstractions;
using FeeLedger.Application.Common.Errors;
using FeeLedger.Domain.Branches;
using FeeLedger.Domain.Common;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace FeeLedger.Application.Features.Branches;

/// <summary><c>POST /branches/{id}/cashiers</c> body.</summary>
public sealed record CreateCashierRequest(string? Name);

public sealed class CreateCashierRequestValidator : AbstractValidator<CreateCashierRequest>
{
    public CreateCashierRequestValidator() =>
        RuleFor(x => x.Name)
            .Must(name => DisplayName.Normalize(name).Length > 0).WithMessage("Name is required.")
            .Must(name => DisplayName.Normalize(name).Length <= Cashier.NameMaxLength)
            .WithMessage($"Name can be at most {Cashier.NameMaxLength} characters.");
}

public sealed record CashierResponse(Guid Id, Guid BranchId, string Name, DateTimeOffset CreatedAt)
{
    public static CashierResponse From(Cashier cashier)
    {
        ArgumentNullException.ThrowIfNull(cashier);
        return new(cashier.Id, cashier.BranchId, cashier.Name, cashier.CreatedAt);
    }
}

/// <summary><c>GET /branches/{id}/cashiers</c>: the branch's cashier list (EX-02), by name.</summary>
public sealed class ListCashiersHandler(IAppDbContext db) : IHandler
{
    public async Task<IReadOnlyList<CashierResponse>> HandleAsync(Guid branchId, CancellationToken ct)
    {
        if (!await db.Branches.AnyAsync(b => b.Id == branchId, ct).ConfigureAwait(false))
        {
            throw BranchErrors.NotFound(branchId);
        }

        return await db.Cashiers.AsNoTracking()
            .Where(c => c.BranchId == branchId)
            .OrderBy(c => c.Name)
            .Select(c => new CashierResponse(c.Id, c.BranchId, c.Name, c.CreatedAt))
            .ToListAsync(ct).ConfigureAwait(false);
    }
}

/// <summary>Adds a cashier to a branch; names are unique per branch ignoring case (index is the backstop).</summary>
public sealed class CreateCashierHandler(IAppDbContext db, TimeProvider clock) : IHandler
{
    public async Task<CashierResponse> HandleAsync(Guid branchId, CreateCashierRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!await db.Branches.AnyAsync(b => b.Id == branchId, ct).ConfigureAwait(false))
        {
            throw BranchErrors.NotFound(branchId);
        }

        var cashier = Cashier.Create(branchId, request.Name ?? string.Empty, clock.GetUtcNow());
        var lowered = cashier.Name.ToLowerInvariant();
#pragma warning disable CA1304, CA1311, CA1862 // lower(name) must translate to SQL, see CreateBranchHandler
        if (await db.Cashiers.AnyAsync(c => c.BranchId == branchId && c.Name.ToLower() == lowered, ct)
                .ConfigureAwait(false))
#pragma warning restore CA1304, CA1311, CA1862
        {
            throw CashierErrors.NameTaken(cashier.Name);
        }

        db.Cashiers.Add(cashier);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return CashierResponse.From(cashier);
    }
}

public static class CashierErrors
{
    public static ConflictException NameTaken(string name) => ConflictException.ForField("name",
        $"This branch already has a cashier named \"{name}\".", ErrorCodes.CashierNameTaken);

    public static NotFoundException NotFound(Guid id) =>
        new($"Cashier {id} was not found.", ErrorCodes.CashierNotFound);

    public static BusinessRuleException NotAtBranch(string name) =>
        new($"{name} is not a cashier at this branch. Pick a cashier of the branch taking the money.",
            ErrorCodes.CashierNotAtBranch,
            new Dictionary<string, string[]>(StringComparer.Ordinal)
            {
                ["cashierId"] = ["This cashier works at another branch."],
            });

    /// <summary>Loads the cashier for a money write and checks they work at <paramref name="branchId"/>.</summary>
    public static async Task<Cashier?> ForBranchAsync(IAppDbContext db, Guid? cashierId, Guid branchId,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(db);
        if (cashierId is null)
        {
            return null;
        }

        var cashier = await db.Cashiers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == cashierId, ct)
                .ConfigureAwait(false)
            ?? throw NotFound(cashierId.Value);
        return cashier.BranchId == branchId ? cashier : throw NotAtBranch(cashier.Name);
    }
}
