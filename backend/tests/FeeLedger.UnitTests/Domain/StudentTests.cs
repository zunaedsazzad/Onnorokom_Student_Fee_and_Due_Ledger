using FeeLedger.Domain.Common;
using FeeLedger.Domain.Programs;
using FeeLedger.Domain.Students;

namespace FeeLedger.UnitTests.Domain;

public class StudentTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch;
    private static readonly Guid BranchId = Guid.NewGuid();

    private static AcademicProgram Hsc() =>
        AcademicProgram.Create("HSC 2027", [("Physics", 6000), ("Chemistry", 5000), ("Math", 7000)], Now);

    private static Student Admit(AcademicProgram program, IReadOnlyCollection<Guid> courseIds, decimal discount = 15,
        string name = " Rahim  Uddin ", string mobile = "+8801712345678") =>
        Student.Admit("0012600001", name, mobile, program, courseIds, BranchId, discount, Now);

    [Fact]
    public void Admit_snapshots_fees_and_totals_from_the_calculator()
    {
        var program = Hsc();

        var student = Admit(program, program.Courses.Select(c => c.Id).ToList());

        Assert.Equal("Rahim Uddin", student.Name);
        Assert.Equal("01712345678", student.Mobile);
        Assert.Equal((18000L, 2700L, 15300L), (student.TotalFee, student.TotalDiscount, student.TotalPayable));
        Assert.Equal(0, student.PaidAmount);
        Assert.Equal(15300, student.Due);
        Assert.Equal(["Physics", "Chemistry", "Math"], student.Courses.Select(c => c.CourseName));
        Assert.Equal([900L, 750L, 1050L], student.Courses.Select(c => c.Discount));
        Assert.All(student.Courses, c => Assert.Equal(c.Fee - c.Discount, c.Payable));
    }

    [Fact]
    public void Courses_follow_program_order_not_the_order_they_were_chosen()
    {
        var program = Hsc();
        var reversed = program.Courses.Select(c => c.Id).Reverse().ToList();

        var student = Admit(program, reversed);

        Assert.Equal(["Physics", "Chemistry", "Math"], student.Courses.Select(c => c.CourseName));
        Assert.Equal([0, 1, 2], student.Courses.Select(c => c.Position));
    }

    [Fact]
    public void Later_fee_changes_do_not_touch_the_snapshot()
    {
        var program = Hsc();
        var student = Admit(program, [program.Courses[0].Id], discount: 0);

        program.Courses[0].ChangeFee(9000, Now);

        Assert.Equal(6000, student.Courses[0].Fee);
        Assert.Equal(6000, student.TotalPayable);
    }

    [Fact]
    public void Admit_rejects_bad_input()
    {
        var program = Hsc();
        var physics = program.Courses[0].Id;
        var other = AcademicProgram.Create("SSC", [("Biology", 100)], Now).Courses[0].Id;

        Assert.Throws<DomainException>(() => Admit(program, []));
        Assert.Throws<DomainException>(() => Admit(program, [physics, physics]));
        Assert.Throws<DomainException>(() => Admit(program, [other]));
        Assert.Throws<DomainException>(() => Admit(program, [physics], discount: 100.01m));
        Assert.Throws<DomainException>(() => Admit(program, [physics], discount: 12.345m));
        Assert.Throws<DomainException>(() => Admit(program, [physics], name: "   "));
        Assert.Throws<DomainException>(() => Admit(program, [physics], mobile: "0171234567"));
        Assert.Throws<DomainException>(() =>
            Student.Admit("12345", "Rahim", "01712345678", program, [physics], BranchId, 0, Now));
    }

    [Theory]
    [InlineData(1, 2026, 1, "0012600001")]
    [InlineData(999, 2027, 99_999, "9992799999")]
    [InlineData(42, 2100, 345, "0420000345")]
    public void Registration_number_is_branch_year_and_serial(short code, int year, int serial, string expected) =>
        Assert.Equal(expected, RegistrationNumber.Format(code, year, serial));

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [InlineData(1, 100_000)]
    public void Registration_number_rejects_out_of_range_parts(short code, int serial) =>
        Assert.Throws<DomainException>(() => RegistrationNumber.Format(code, 2026, serial));
}
