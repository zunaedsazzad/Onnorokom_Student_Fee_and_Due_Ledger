using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.RegularExpressions;

namespace FeeLedger.Domain.Students;

/// <summary>
/// Bangladeshi mobile numbers: 11 digits, <c>01[3-9]</c> + 8 digits. Accepts the country-code forms
/// (<c>+8801…</c>, <c>8801…</c>) and common separators, and normalises to <c>01XXXXXXXXX</c>.
/// </summary>
public static partial class MobileNumber
{
    public static bool TryNormalize(string? input, [NotNullWhen(true)] out string? normalized)
    {
        normalized = null;
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        var trimmed = input.Trim();
        var digits = new StringBuilder(trimmed.Length);
        for (var i = 0; i < trimmed.Length; i++)
        {
            var c = trimmed[i];
            if (char.IsAsciiDigit(c))
            {
                digits.Append(c);
            }
            else if (c is '+' && i == 0)
            {
                continue;
            }
            else if (c is not (' ' or '-'))
            {
                return false;
            }
        }

        var candidate = digits.ToString();
        if (candidate.Length == 13 && candidate.StartsWith("880", StringComparison.Ordinal))
        {
            candidate = candidate[2..];
        }

        if (!LocalFormat().IsMatch(candidate))
        {
            return false;
        }

        normalized = candidate;
        return true;
    }

    [GeneratedRegex("^01[3-9][0-9]{8}$", RegexOptions.CultureInvariant)]
    private static partial Regex LocalFormat();
}
