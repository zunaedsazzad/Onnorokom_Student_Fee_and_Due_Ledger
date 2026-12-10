using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace FeeLedger.Domain.Branches;

/// <summary>
/// A branch's 3-digit code, <c>001</c>–<c>999</c>. It is the first part of every receipt number
/// (code + 7-digit serial, FR-RC-02), so it is stored as a number and always shown zero-padded.
/// </summary>
public static class BranchCode
{
    public const short Min = 1;
    public const short Max = 999;

    /// <summary>Parses exactly three ASCII digits, rejecting <c>000</c>.</summary>
    public static bool TryParse(string? input, [NotNullWhen(true)] out short? code)
    {
        code = null;
        if (input is not { Length: 3 } || !input.All(char.IsAsciiDigit))
        {
            return false;
        }

        var value = short.Parse(input, NumberStyles.None, CultureInfo.InvariantCulture);
        if (value is < Min or > Max)
        {
            return false;
        }

        code = value;
        return true;
    }

    public static string Format(short code) => code.ToString("D3", CultureInfo.InvariantCulture);
}
