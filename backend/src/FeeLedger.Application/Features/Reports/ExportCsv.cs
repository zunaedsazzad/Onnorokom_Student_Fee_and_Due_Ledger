using FeeLedger.Application.Common.Csv;
using FeeLedger.Application.Features.Students;

namespace FeeLedger.Application.Features.Reports;

/// <summary>The student list and the due report as CSV for the accounts team (EX-12).</summary>
public static class ExportCsv
{
    public static byte[] Students(IReadOnlyList<StudentListItem> students)
    {
        ArgumentNullException.ThrowIfNull(students);
        var csv = new CsvFile().Line("Registration no", "Student", "Mobile", "Program", "Admission branch",
            "Payable", "Paid", "Due", "Admitted (Dhaka)");
        foreach (var s in students)
        {
            csv.Line(s.RegistrationNo, s.Name, s.Mobile, s.ProgramName, s.AdmissionBranchName,
                CsvFile.Number(s.TotalPayable), CsvFile.Number(s.PaidAmount), CsvFile.Number(s.Due),
                CsvFile.Time(s.AdmittedAt));
        }

        return csv.ToBytes();
    }

    public static string DueReportFileName(DueReportResponse report)
    {
        ArgumentNullException.ThrowIfNull(report);
        return report.AsOf is { } day
            ? $"due-report-{report.BranchCode}-{CsvFile.Date(day)}.csv"
            : $"due-report-{report.BranchCode}.csv";
    }

    public static byte[] DueReport(DueReportResponse report)
    {
        ArgumentNullException.ThrowIfNull(report);
        var csv = new CsvFile().Line("Program", "Students", "Payable", "Paid", "Due", "Students with due");
        foreach (var p in report.Programs)
        {
            csv.Line(p.Name, CsvFile.Number(p.Students), CsvFile.Number(p.Payable), CsvFile.Number(p.Paid),
                CsvFile.Number(p.Due), CsvFile.Number(p.StudentsWithDue));
        }

        var t = report.Totals;
        csv.Line("Total", CsvFile.Number(t.Students), CsvFile.Number(t.Payable), CsvFile.Number(t.Paid),
                CsvFile.Number(t.Due), CsvFile.Number(t.StudentsWithDue))
            .Blank()
            .Line("Branch", $"{report.BranchName} ({report.BranchCode})")
            .Line("As of", report.AsOf is { } day ? CsvFile.Date(day) : "Now");
        return csv.ToBytes();
    }
}
