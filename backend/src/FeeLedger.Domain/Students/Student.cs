using FeeLedger.Domain.Common;
using FeeLedger.Domain.Fees;
using FeeLedger.Domain.Programs;

namespace FeeLedger.Domain.Students;

/// <summary>
/// An admitted student with a fee snapshot: the chosen courses' fees at admission, the discount
/// and the resulting payable (FR-AD-04, BR-03..06). <see cref="PaidAmount"/> moves with payments
/// and reversals; <see cref="Due"/> is computed by the database as payable − paid.
/// </summary>
public sealed class Student : Entity
{
    public const int NameMaxLength = 100;

    private readonly List<StudentCourse> _courses = [];

    private Student() { } // EF Core

    public string RegistrationNo { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    /// <summary>Normalised <c>01XXXXXXXXX</c>; see <see cref="MobileNumber"/>.</summary>
    public string Mobile { get; private set; } = null!;

    public Guid ProgramId { get; private set; }

    /// <summary>The branch selected in the top dropdown at admission (used by the due report).</summary>
    public Guid AdmissionBranchId { get; private set; }

    /// <summary>0–100 with at most two decimals (BR-02).</summary>
    public decimal DiscountPercent { get; private set; }

    public long TotalFee { get; private set; }

    public long TotalDiscount { get; private set; }

    public long TotalPayable { get; private set; }

    public long PaidAmount { get; private set; }

    /// <summary>Generated column <c>total_payable - paid_amount</c>; read-only here.</summary>
    public long Due { get; private set; }

    public DateTimeOffset AdmittedAt { get; private set; }

    /// <summary>In the program's course order.</summary>
    public IReadOnlyList<StudentCourse> Courses => _courses;

    /// <summary>
    /// Admits a student into <paramref name="program"/> with the chosen courses. Fees are read from
    /// the courses now and copied; the order follows the program so the BR-06 tie-break ("earlier
    /// course") does not depend on the order the courses were ticked.
    /// </summary>
    public static Student Admit(
        string registrationNo,
        string name,
        string mobile,
        AcademicProgram program,
        IReadOnlyCollection<Guid> courseIds,
        Guid admissionBranchId,
        decimal discountPercent,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(courseIds);

        var normalizedName = DisplayName.Normalize(name);
        if (normalizedName.Length is 0 or > NameMaxLength)
        {
            throw new DomainException($"Student name must be 1–{NameMaxLength} characters.");
        }

        if (!MobileNumber.TryNormalize(mobile, out var normalizedMobile))
        {
            throw new DomainException("Mobile must be a Bangladeshi mobile number like 01712345678.");
        }

        if (registrationNo is not { Length: RegistrationNumber.Length } || !registrationNo.All(char.IsAsciiDigit))
        {
            throw new DomainException("Registration number must be 10 digits.");
        }

        var chosen = new HashSet<Guid>(courseIds);
        if (chosen.Count == 0 || chosen.Count != courseIds.Count)
        {
            throw new DomainException("Choose at least one course, each only once.");
        }

        var courses = program.Courses.Where(c => chosen.Contains(c.Id)).OrderBy(c => c.Position).ToList();
        if (courses.Count != chosen.Count)
        {
            throw new DomainException("Every chosen course must belong to the student's program.");
        }

        var breakdown = FeeCalculator.Calculate(courses.Select(c => c.Fee).ToList(), discountPercent);

        var student = new Student
        {
            RegistrationNo = registrationNo,
            Name = normalizedName,
            Mobile = normalizedMobile,
            ProgramId = program.Id,
            AdmissionBranchId = admissionBranchId,
            DiscountPercent = discountPercent,
            TotalFee = breakdown.TotalFee,
            TotalDiscount = breakdown.TotalDiscount,
            TotalPayable = breakdown.TotalPayable,
            PaidAmount = 0,
            Due = breakdown.TotalPayable,
            AdmittedAt = now,
        };

        for (var i = 0; i < courses.Count; i++)
        {
            var line = breakdown.Lines[i];
            student._courses.Add(new StudentCourse(student.Id, courses[i].Id, i, courses[i].Name, line.Fee, line.Discount));
        }

        return student;
    }

    /// <summary>
    /// Adds a payment to <see cref="PaidAmount"/>. Only <see cref="Ledger.Payment.Record"/> calls
    /// this, under the student's row lock. The amount may never exceed the due (BR-07, BR-08); the
    /// handler checks first for a friendly 422, and the database CHECK is the last line of defence.
    /// </summary>
    internal void ApplyPayment(long amount)
    {
        if (amount <= 0)
        {
            throw new DomainException("A payment must be more than 0 taka.");
        }

        if (amount > Due)
        {
            throw new DomainException($"Amount {amount} is more than the current due of {Due}.");
        }

        PaidAmount += amount;
        Due = TotalPayable - PaidAmount;
    }

    /// <summary>
    /// Takes a reversed payment back off <see cref="PaidAmount"/>, so the due rises by that amount
    /// (FR-RV-04). Only <see cref="Ledger.Reversal.Record"/> calls this, under the row lock.
    /// </summary>
    internal void ApplyReversal(long amount)
    {
        if (amount <= 0 || amount > PaidAmount)
        {
            throw new DomainException($"Cannot reverse {amount}: only {PaidAmount} is paid.");
        }

        PaidAmount -= amount;
        Due = TotalPayable - PaidAmount;
    }
}
