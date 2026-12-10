using FeeLedger.Domain.Common;
using FeeLedger.Domain.Programs;

namespace FeeLedger.UnitTests.Domain;

public class ProgramTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch;

    private static AcademicProgram Hsc() =>
        AcademicProgram.Create("HSC 2027", [("Physics", 5000), ("Chemistry", 4500)], Now);

    [Fact]
    public void Create_keeps_courses_in_entry_order_with_normalised_names()
    {
        var program = AcademicProgram.Create(" HSC  2027 ", [(" Physics  1st ", 5000), ("Math", 0)], Now);

        Assert.Equal("HSC 2027", program.Name);
        Assert.Equal(["Physics 1st", "Math"], program.Courses.Select(c => c.Name));
        Assert.Equal([0, 1], program.Courses.Select(c => c.Position));
        Assert.All(program.Courses, c => Assert.Equal(program.Id, c.ProgramId));
    }

    [Fact]
    public void Create_rejects_no_courses_too_many_courses_and_duplicates()
    {
        Assert.Throws<DomainException>(() => AcademicProgram.Create("HSC", [], Now));
        Assert.Throws<DomainException>(() => AcademicProgram.Create("HSC",
            Enumerable.Range(0, 51).Select(i => ($"C{i}", 1L)).ToList(), Now));
        Assert.Throws<DomainException>(() => AcademicProgram.Create("HSC", [("Physics", 1), ("PHYSICS ", 2)], Now));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(Course.MaxFee + 1)]
    public void Fee_must_be_in_range(long fee)
    {
        Assert.Throws<DomainException>(() => AcademicProgram.Create("HSC", [("Physics", fee)], Now));
        Assert.Throws<DomainException>(() => Hsc().Courses[0].ChangeFee(fee, Now));
    }

    [Fact]
    public void Change_fee_returns_a_history_row_with_old_and_new_fee()
    {
        var physics = Hsc().Courses[0];
        var later = Now.AddDays(1);

        var change = physics.ChangeFee(5500, later);

        Assert.NotNull(change);
        Assert.Equal((physics.Id, 5000L, 5500L, later), (change.CourseId, change.OldFee, change.NewFee, change.ChangedAt));
        Assert.Equal(5500, physics.Fee);
        Assert.Equal(later, physics.UpdatedAt);
    }

    [Fact]
    public void Same_fee_is_a_no_op()
    {
        var physics = Hsc().Courses[0];

        Assert.Null(physics.ChangeFee(5000, Now.AddDays(1)));
        Assert.Equal(Now, physics.UpdatedAt);
    }
}
