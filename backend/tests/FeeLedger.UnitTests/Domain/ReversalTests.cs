using FeeLedger.Domain.Common;
using FeeLedger.Domain.Ledger;
using FeeLedger.Domain.Programs;
using FeeLedger.Domain.Students;

namespace FeeLedger.UnitTests.Domain;

public class ReversalTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 6, 0, 0, TimeSpan.Zero);
    private static readonly Guid PaymentBranch = Guid.NewGuid();
    private static readonly Guid ReversingBranch = Guid.NewGuid();
    private static readonly string Fingerprint = new('b', Payment.FingerprintLength);

    /// <summary>Payable 15,300, with 5,000 and 3,000 paid (due 7,300).</summary>
    private static (Student Student, Payment First, Payment Second) Paid()
    {
        var program = AcademicProgram.Create("HSC 2027", [("Physics", 6000), ("Chemistry", 5000), ("Math", 7000)], Now);
        var student = Student.Admit("0012600001", "Rahim Uddin", "01712345678", program,
            program.Courses.Select(c => c.Id).ToList(), PaymentBranch, 15, Now);
        var first = Payment.Record(student, PaymentBranch, 1, 1, 5000, null, Now, "pay-1", Fingerprint);
        var second = Payment.Record(student, PaymentBranch, 1, 2, 3000, null, Now, "pay-2", Fingerprint);
        return (student, first, second);
    }

    private static Reversal Reverse(Payment payment, Student student, string reason = "Wrong student",
        string key = "rev-1") =>
        Reversal.Record(payment, student, ReversingBranch, reason, Now.AddHours(1), key, Fingerprint);

    [Fact]
    public void A_reversal_raises_the_due_by_the_payment_amount()
    {
        var (student, first, _) = Paid();

        var reversal = Reverse(first, student);

        Assert.Equal((3000L, 12300L), (student.PaidAmount, student.Due));
        Assert.Equal((5000L, 12300L), (reversal.Amount, reversal.DueAfter));
        Assert.Equal(first.Id, reversal.PaymentId);
        Assert.Equal((PaymentBranch, ReversingBranch), (reversal.PaymentBranchId, reversal.ReversingBranchId));
        Assert.Equal(Now.AddHours(1), reversal.ReversedAt);
    }

    [Fact]
    public void The_payment_itself_is_not_changed()
    {
        var (student, first, _) = Paid();
        var before = (first.Amount, first.ReceiptNo, first.DueAfter, first.ReceivedAt, first.RecordedAt);

        Reverse(first, student);

        Assert.Equal(before, (first.Amount, first.ReceiptNo, first.DueAfter, first.ReceivedAt, first.RecordedAt));
    }

    [Theory]
    [InlineData("  oops  ", false)]
    [InlineData("   Wrong student entered   ", true)]
    [InlineData("12345", true)]
    [InlineData("1234", false)]
    public void The_reason_is_trimmed_and_needs_5_characters(string reason, bool allowed)
    {
        var (student, first, _) = Paid();

        if (allowed)
        {
            Assert.Equal(reason.Trim(), Reverse(first, student, reason).Reason);
        }
        else
        {
            Assert.Throws<DomainException>(() => Reverse(first, student, reason));
            Assert.Equal(8000, student.PaidAmount);
        }
    }

    [Fact]
    public void A_reason_longer_than_500_characters_is_refused()
    {
        var (student, first, _) = Paid();

        Assert.Throws<DomainException>(() => Reverse(first, student, new string('r', 501)));
    }

    [Fact]
    public void A_payment_cannot_be_reversed_against_another_student()
    {
        var (_, first, _) = Paid();
        var (other, _, _) = Paid();

        Assert.Throws<DomainException>(() => Reverse(first, other));
        Assert.Equal(8000, other.PaidAmount);
    }
}
