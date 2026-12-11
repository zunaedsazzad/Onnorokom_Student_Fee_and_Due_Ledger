using System.Globalization;
using FeeLedger.Application.Common.Csv;

namespace FeeLedger.Application.Features.Reports;

/// <summary>
/// The collection report as CSV for cash reconciliation in Excel (FR-CL-07). Reversals are negative
/// amounts so the Amount column sums to net cash. Quoting and encoding: <see cref="CsvFile"/>.
/// </summary>
public static class CollectionCsv
{
    public const string ContentType = CsvFile.ContentType;

    public static string FileName(CollectionReportResponse report)
    {
        ArgumentNullException.ThrowIfNull(report);
        return $"collection-{report.BranchCode}-{report.Date.ToString(GetCollectionReportHandler.DateFormat, CultureInfo.InvariantCulture)}.csv";
    }

    /// <summary>The file's bytes, starting with the UTF-8 BOM.</summary>
    public static byte[] ToBytes(CollectionReportResponse report) => Build(report).ToBytes();

    public static string ToText(CollectionReportResponse report) => Build(report).ToString();

    private static CsvFile Build(CollectionReportResponse report)
    {
        ArgumentNullException.ThrowIfNull(report);
        // Method, transaction id and cashier (EX-02/03) are appended, so the original columns keep their place.
        var csv = new CsvFile().Line("Type", "Receipt no", "Registration no", "Student", "Amount", "Time (Dhaka)",
            "Reason", "Original payment time (Dhaka)", "Reversed at branch", "Method", "Transaction id", "Cashier");

        foreach (var p in report.Payments)
        {
            csv.Line("Payment", p.ReceiptNo, p.RegistrationNo, p.StudentName, CsvFile.Number(p.Amount),
                CsvFile.Time(p.ReceivedAt), "", "", "", p.Method, p.TransactionId ?? "", p.CashierName ?? "");
        }

        foreach (var r in report.Reversals)
        {
            csv.Line("Reversal", r.ReceiptNo, r.RegistrationNo, r.StudentName, CsvFile.Number(-r.Amount),
                CsvFile.Time(r.ReversedAt), r.Reason, CsvFile.Time(r.PaymentReceivedAt), r.ReversingBranchName,
                r.Method, "", r.CashierName ?? "");
        }

        var s = report.Summary;
        csv.Blank()
            .Line("Branch", $"{report.BranchName} ({report.BranchCode})")
            .Line("Date", CsvFile.Date(report.Date))
            .Line("Payments", CsvFile.Number(s.PaymentCount))
            .Line("Gross collected", CsvFile.Number(s.GrossCollected))
            .Line("Reversals", CsvFile.Number(s.ReversalCount))
            .Line("Total reversed", CsvFile.Number(s.TotalReversed))
            .Line("Net cash", CsvFile.Number(s.NetCash));
        foreach (var m in s.ByMethod)
        {
            csv.Line($"Net {m.Method}", CsvFile.Number(m.Net));
        }

        return csv;
    }
}
