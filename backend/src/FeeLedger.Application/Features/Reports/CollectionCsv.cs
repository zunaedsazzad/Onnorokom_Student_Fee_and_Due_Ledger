using System.Globalization;
using System.Text;
using FeeLedger.Domain.Time;

namespace FeeLedger.Application.Features.Reports;

/// <summary>
/// The collection report as CSV for cash reconciliation in Excel (FR-CL-07). UTF-8 with a BOM so
/// Excel reads Bangla names correctly; times are Dhaka local; reversals are negative amounts so the
/// Amount column sums to net cash.
/// </summary>
public static class CollectionCsv
{
    public const string ContentType = "text/csv; charset=utf-8";

    private static readonly UTF8Encoding Utf8WithBom = new(encoderShouldEmitUTF8Identifier: true);

    public static string FileName(CollectionReportResponse report)
    {
        ArgumentNullException.ThrowIfNull(report);
        return $"collection-{report.BranchCode}-{report.Date.ToString(GetCollectionReportHandler.DateFormat, CultureInfo.InvariantCulture)}.csv";
    }

    /// <summary>The file's bytes, starting with the UTF-8 BOM.</summary>
    public static byte[] ToBytes(CollectionReportResponse report)
    {
        var text = ToText(report);
        return [.. Utf8WithBom.GetPreamble(), .. Utf8WithBom.GetBytes(text)];
    }

    public static string ToText(CollectionReportResponse report)
    {
        ArgumentNullException.ThrowIfNull(report);
        var csv = new StringBuilder();
        Line(csv, "Type", "Receipt no", "Registration no", "Student", "Amount", "Time (Dhaka)", "Reason",
            "Original payment time (Dhaka)", "Reversed at branch");

        foreach (var p in report.Payments)
        {
            Line(csv, "Payment", p.ReceiptNo, p.RegistrationNo, p.StudentName, Amount(p.Amount), Time(p.ReceivedAt),
                "", "", "");
        }

        foreach (var r in report.Reversals)
        {
            Line(csv, "Reversal", r.ReceiptNo, r.RegistrationNo, r.StudentName, Amount(-r.Amount), Time(r.ReversedAt),
                r.Reason, Time(r.PaymentReceivedAt), r.ReversingBranchName);
        }

        var s = report.Summary;
        csv.Append("\r\n");
        Line(csv, "Branch", $"{report.BranchName} ({report.BranchCode})");
        Line(csv, "Date", report.Date.ToString(GetCollectionReportHandler.DateFormat, CultureInfo.InvariantCulture));
        Line(csv, "Payments", Amount(s.PaymentCount));
        Line(csv, "Gross collected", Amount(s.GrossCollected));
        Line(csv, "Reversals", Amount(s.ReversalCount));
        Line(csv, "Total reversed", Amount(s.TotalReversed));
        Line(csv, "Net cash", Amount(s.NetCash));
        return csv.ToString();
    }

    private static string Amount(long value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Time(DateTimeOffset instant) =>
        DhakaTime.ToDhaka(instant).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

    private static void Line(StringBuilder csv, params string[] fields)
    {
        csv.AppendJoin(',', fields.Select(Escape)).Append("\r\n");
    }

    /// <summary>
    /// RFC 4180 quoting, plus a leading apostrophe on text that Excel would run as a formula
    /// (<c>=</c>, <c>+</c>, <c>-</c>, <c>@</c>): a reason typed by a cashier must stay text.
    /// Numbers are written by this class and never start with those characters except a minus sign
    /// on reversal amounts, which is passed through as a number.
    /// </summary>
    private static string Escape(string field)
    {
        var isNumber = long.TryParse(field, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _);
        if (!isNumber && field.Length > 0 && field[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
        {
            field = "'" + field;
        }

        return field.IndexOfAny([',', '"', '\r', '\n']) >= 0
            ? "\"" + field.Replace("\"", "\"\"", StringComparison.Ordinal) + "\""
            : field;
    }
}
