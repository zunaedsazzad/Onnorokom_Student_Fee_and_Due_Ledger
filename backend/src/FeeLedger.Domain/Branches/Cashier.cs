using FeeLedger.Domain.Common;

namespace FeeLedger.Domain.Branches;

/// <summary>
/// A person who takes money at one branch (EX-02). There is no login, so the cashier is picked from
/// this list at the desk; every payment and reversal keeps the id and a copy of the name, so a later
/// rename never changes who is on an old receipt.
/// </summary>
public sealed class Cashier : Entity
{
    public const int NameMaxLength = 100;

    private Cashier() { } // EF Core

    public Guid BranchId { get; private set; }

    public string Name { get; private set; } = null!;

    public DateTimeOffset CreatedAt { get; private set; }

    public static Cashier Create(Guid branchId, string name, DateTimeOffset now)
    {
        var normalized = DisplayName.Normalize(name);
        if (normalized.Length is 0 or > NameMaxLength)
        {
            throw new DomainException($"Cashier name must be 1–{NameMaxLength} characters.");
        }

        return new Cashier { BranchId = branchId, Name = normalized, CreatedAt = now };
    }
}
