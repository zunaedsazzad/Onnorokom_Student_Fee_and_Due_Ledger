using FeeLedger.Application.Common.Errors;
using FeeLedger.Domain.Students;

namespace FeeLedger.Application.Features.Students;

/// <summary>A student's fee snapshot and current balance (FR-AD-05).</summary>
public sealed record StudentResponse(
    Guid Id,
    string RegistrationNo,
    string Name,
    string Mobile,
    Guid ProgramId,
    string ProgramName,
    Guid AdmissionBranchId,
    string AdmissionBranchName,
    decimal DiscountPercent,
    long TotalFee,
    long TotalDiscount,
    long TotalPayable,
    long PaidAmount,
    long Due,
    DateTimeOffset AdmittedAt,
    IReadOnlyList<StudentCourseResponse> Courses)
{
    public static StudentResponse From(Student student, string programName, string branchName)
    {
        ArgumentNullException.ThrowIfNull(student);
        return new(student.Id, student.RegistrationNo, student.Name, student.Mobile, student.ProgramId, programName,
            student.AdmissionBranchId, branchName, student.DiscountPercent, student.TotalFee, student.TotalDiscount,
            student.TotalPayable, student.PaidAmount, student.Due, student.AdmittedAt,
            student.Courses.OrderBy(c => c.Position).Select(StudentCourseResponse.From).ToList());
    }
}

/// <summary>One course line as snapshotted at admission.</summary>
public sealed record StudentCourseResponse(Guid CourseId, string Name, long Fee, long Discount, long Payable)
{
    public static StudentCourseResponse From(StudentCourse line)
    {
        ArgumentNullException.ThrowIfNull(line);
        return new(line.CourseId, line.CourseName, line.Fee, line.Discount, line.Payable);
    }
}

/// <summary>Payment status on the ledger (FR-SD-02).</summary>
public static class PaymentStatus
{
    public const string Active = "Active";
    public const string Reversed = "Reversed";
}

/// <summary>One payment on the student's ledger (FR-SD-02).</summary>
public sealed record LedgerPaymentResponse(
    Guid Id,
    string ReceiptNo,
    long Amount,
    DateTimeOffset ReceivedAt,
    DateTimeOffset RecordedAt,
    Guid BranchId,
    string BranchName,
    string Status,
    long DueAfter,
    string Method,
    string? TransactionId,
    string? CashierName);

/// <summary>One reversal on the student's ledger (FR-SD-03).</summary>
public sealed record LedgerReversalResponse(
    Guid Id,
    Guid PaymentId,
    string ReceiptNo,
    long Amount,
    string Reason,
    DateTimeOffset ReversedAt,
    Guid ReversingBranchId,
    string ReversingBranchName,
    long DueAfter,
    string? CashierName);

/// <summary>
/// <c>GET /students/{id}</c>: the fee snapshot and balance, every payment (newest first) and every
/// reversal (newest first) (FR-SD-01..03).
/// </summary>
public sealed record StudentLedgerResponse(
    StudentResponse Student,
    IReadOnlyList<LedgerPaymentResponse> Payments,
    IReadOnlyList<LedgerReversalResponse> Reversals);

/// <summary>Something the operator should know that did not stop the request (FR-AD-08).</summary>
public sealed record WarningResponse(string Code, string Message);

/// <summary><c>POST /students</c> result: the new student plus any warnings.</summary>
public sealed record AdmissionResponse(StudentResponse Student, IReadOnlyList<WarningResponse> Warnings);

public static class StudentErrors
{
    public static NotFoundException NotFound(Guid id) =>
        new($"Student {id} was not found.", ErrorCodes.StudentNotFound);

    public static BusinessRuleException SeriesExhausted() =>
        new("This branch has used all 99,999 registration numbers for this year.",
            ErrorCodes.RegistrationSeriesExhausted);
}
