using System.Text.RegularExpressions;
using FeeLedger.Domain.Common;

namespace FeeLedger.Domain.Ledger;

/// <summary>
/// How the money came in (EX-03). Cash needs nothing more; every other method needs the provider's
/// transaction id so the branch can match it against the bKash/Nagad/bank statement.
/// </summary>
public static partial class PaymentMethod
{
    public const string Cash = "Cash";
    public const string BKash = "bKash";
    public const string Nagad = "Nagad";
    public const string Rocket = "Rocket";
    public const string Card = "Card";
    public const string Bank = "Bank";

    public const int TransactionIdMaxLength = 64;

    public static readonly IReadOnlyList<string> All = [Cash, BKash, Nagad, Rocket, Card, Bank];

    /// <summary>The method as stored (exact spelling), or null when it is not one of <see cref="All"/>.</summary>
    public static string? Parse(string? method) =>
        string.IsNullOrWhiteSpace(method)
            ? Cash
            : All.FirstOrDefault(m => string.Equals(m, method.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>Trimmed and upper-cased, so "8n7a 6d5" and "8N7A6D5" are the same id; null when empty.</summary>
    public static string? NormalizeTransactionId(string? transactionId)
    {
        if (string.IsNullOrWhiteSpace(transactionId))
        {
            return null;
        }

        return Spaces().Replace(transactionId, string.Empty).ToUpperInvariant();
    }

    public static bool IsValidTransactionId(string id) =>
        id.Length <= TransactionIdMaxLength && TransactionIdChars().IsMatch(id);

    /// <summary>Checks the pair: cash takes no id, any other method needs one.</summary>
    public static void EnsureValid(string method, string? transactionId)
    {
        if (!All.Contains(method))
        {
            throw new DomainException($"Payment method must be one of {string.Join(", ", All)}.");
        }

        if (method == Cash && transactionId is not null)
        {
            throw new DomainException("A cash payment has no transaction id.");
        }

        if (method != Cash && (transactionId is null || !IsValidTransactionId(transactionId)))
        {
            throw new DomainException($"A {method} payment needs its transaction id.");
        }
    }

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Spaces();

    [GeneratedRegex(@"^[A-Za-z0-9\-_/.]+$", RegexOptions.CultureInvariant)]
    private static partial Regex TransactionIdChars();
}
