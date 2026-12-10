using System.Globalization;
using FeeLedger.Application.Common.Errors;

namespace FeeLedger.Application.Features.Reports;

/// <summary>Strict <c>YYYY-MM-DD</c> query parameters shared by the reports.</summary>
public static class ReportDates
{
    public const string Format = "yyyy-MM-dd";

    /// <summary>Null or blank gives null; anything else must be a real calendar date, or 400 <c>INVALID_DATE</c> on <paramref name="field"/>.</summary>
    public static DateOnly? ParseOptional(string? value, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (DateOnly.TryParseExact(value, Format, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
        {
            return day;
        }

        const string message = "Date must be a real calendar date written as YYYY-MM-DD, for example 2026-12-10.";
        throw new BadRequestException(message, ErrorCodes.InvalidDate,
            new Dictionary<string, string[]>(StringComparer.Ordinal) { [field] = [message] });
    }
}
