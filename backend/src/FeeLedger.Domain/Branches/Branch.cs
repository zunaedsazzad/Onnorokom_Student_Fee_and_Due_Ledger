using System.Text.RegularExpressions;
using FeeLedger.Domain.Common;

namespace FeeLedger.Domain.Branches;

/// <summary>A physical branch that admits students and collects fees (FR-BR-01).</summary>
public sealed partial class Branch : Entity
{
    public const int NameMaxLength = 100;

    private Branch() { } // EF Core

    public string Name { get; private set; } = null!;

    /// <summary>1–999; see <see cref="BranchCode"/>.</summary>
    public short Code { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Created together with the branch, so the first payment never has to create it.</summary>
    public BranchReceiptCounter ReceiptCounter { get; private set; } = null!;

    public static Branch Create(string name, short code, DateTimeOffset now)
    {
        var normalized = NormalizeName(name);
        if (normalized.Length is 0 or > NameMaxLength)
        {
            throw new DomainException($"Branch name must be 1–{NameMaxLength} characters.");
        }

        if (code is < BranchCode.Min or > BranchCode.Max)
        {
            throw new DomainException("Branch code must be between 001 and 999.");
        }

        var branch = new Branch { Name = normalized, Code = code, CreatedAt = now };
        branch.ReceiptCounter = new BranchReceiptCounter(branch.Id);
        return branch;
    }

    /// <summary>Trims and collapses inner whitespace, so "Mirpur  Branch " equals "Mirpur Branch".</summary>
    public static string NormalizeName(string? name) =>
        name is null ? string.Empty : Whitespace().Replace(name.Trim(), " ");

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Whitespace();
}
