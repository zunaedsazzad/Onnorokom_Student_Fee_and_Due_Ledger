using System.Text.RegularExpressions;

namespace FeeLedger.Domain.Common;

/// <summary>
/// Names typed by staff (branches, programs, courses): trimmed with inner whitespace collapsed, so
/// "Mirpur  DOHS " and "Mirpur DOHS" are the same name. Uniqueness on top of this ignores case.
/// </summary>
public static partial class DisplayName
{
    public static string Normalize(string? name) =>
        name is null ? string.Empty : Whitespace().Replace(name.Trim(), " ");

    /// <summary>Key for case-insensitive comparison; matches PostgreSQL <c>lower()</c> for names.</summary>
    public static string ComparisonKey(string? name) => Normalize(name).ToLowerInvariant();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Whitespace();
}
