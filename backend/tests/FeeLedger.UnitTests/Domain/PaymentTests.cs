using FeeLedger.Domain.Common;
using FeeLedger.Domain.Ledger;
using FeeLedger.Domain.Programs;
using FeeLedger.Domain.Students;

namespace FeeLedger.UnitTests.Domain;

public class PaymentTests
{
    /// <summary>10 Dec 2026, 12:00 Dhaka, with sub-microsecond ticks like a real clock.</summary>
    private static readonly DateTimeOffset Now = new DateTimeOffset(2026, 12, 10, 6, 0, 0, TimeSpan.Zero).AddTicks(1234567);

    private static readonly Guid BranchId = Guid.NewGuid();
    private static readonly string Fingerprint = new('a', Payment.FingerprintLength);

    /// <summary>Payable 15,300 (18,000 at 15% off).</summary>
    private static Student NewStudent()
    {
        var program = AcademicProgram.Create("HSC 2027", [("Physics", 6000), ("Chemistry", 5000), ("Math", 7000)], Now);
        return Student.Admit("0012600001", "Rahim Uddin", "01712345678", program,
            program.Courses.Select(c => c.Id).ToList(), BranchId, 15, Now);
    }

    private static Payment Pay(Student student, long amount, long serial = 42, DateTimeOffset? receivedAt = null,
        string key = "key-1") =>
        Payment.Record(student, BranchId, 1, serial, amount, receivedAt, Now, key, Fingerprint);

    [Theory]
    [InlineData(1, 42, "0010000042")]
    [InlineData(999, 1, "9990000001")]
    [InlineData(12, 9_999_999, "0129999999")]
    public void Receipt_number_is_branch_code_and_7_digit_serial(short code, long serial, string expected) =>
        Assert.Equal(expected, ReceiptNumber.Format(code, serial));

    [Theory]
    [InlineData(1, 0)]
    [InlineData(1, 10_000_000)]
    [InlineData(0, 1)]
    [InlineData(1000, 1)]
    public void Receipt_number_rejects_out_of_range_parts(short code, long serial) =>
        Assert.Throws<DomainException>(() => ReceiptNumber.Format(code, serial));

    [Fact]
    public void A_payment_moves_onto_the_balance_and_remembers_the_due_after_it()
    {
        var student = NewStudent();

        var first = Pay(student, 5000, serial: 1);
        var second = Pay(student, 3000, serial: 2, key: "key-2");

        Assert.Equal((8000L, 7300L), (student.PaidAmount, student.Due)); // BR-07 example
        Assert.Equal((10300L, 7300L), (first.DueAfter, second.DueAfter));
        Assert.Equal(("0010000001", "0010000002"), (first.ReceiptNo, second.ReceiptNo));
        Assert.Equal(student.Id, first.StudentId);
    }

    [Fact]
    public void Paying_exactly_the_due_clears_it()
    {
        var student = NewStudent();

        var payment = Pay(student, 15300);

        Assert.Equal(0, student.Due);
        Assert.Equal(0, payment.DueAfter);
    }

    [Theory]
    [InlineData(15301)]
    [InlineData(0)]
    [InlineData(-5)]
    public void Amounts_above_the_due_or_not_positive_are_refused_and_change_nothing(long amount)
    {
        var student = NewStudent();

        Assert.Throws<DomainException>(() => Pay(student, amount));
        Assert.Equal((0L, 15300L), (student.PaidAmount, student.Due));
    }

    [Fact]
    public void Times_are_stored_in_utc_at_microsecond_precision()
    {
        var student = NewStudent();
        var receivedDhaka = new DateTimeOffset(2026, 12, 9, 23, 30, 0, TimeSpan.FromHours(6)).AddTicks(7);

        var payment = Pay(student, 100, receivedAt: receivedDhaka);

        Assert.Equal(TimeSpan.Zero, payment.ReceivedAt.Offset);
        Assert.Equal(receivedDhaka.AddTicks(-7), payment.ReceivedAt);
        Assert.Equal(Now.AddTicks(-7), payment.RecordedAt);
        Assert.Equal(0, payment.RecordedAt.Ticks % 10);
    }

    [Fact]
    public void Received_time_defaults_to_the_recorded_time()
    {
        var payment = Pay(NewStudent(), 100);

        Assert.Equal(payment.RecordedAt, payment.ReceivedAt);
    }

    [Fact]
    public void A_future_received_time_is_refused()
    {
        var student = NewStudent();

        Assert.Throws<DomainException>(() => Pay(student, 100, receivedAt: Now.AddMinutes(1)));
        Assert.Equal(0, student.PaidAmount);
    }

    [Theory]
    [InlineData("")]
    [InlineData("0123456789012345678901234567890123456789012345678901234567890123x")]
    public void An_idempotency_key_must_be_1_to_64_characters(string key) =>
        Assert.Throws<DomainException>(() => Pay(NewStudent(), 100, key: key));
}
