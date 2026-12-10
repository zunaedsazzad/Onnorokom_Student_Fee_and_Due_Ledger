using FeeLedger.Domain.Branches;
using FeeLedger.Domain.Programs;
using FeeLedger.Domain.Students;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FeeLedger.Infrastructure.Persistence.Configurations;

internal sealed class StudentConfiguration : IEntityTypeConfiguration<Student>
{
    public const string RegistrationNoUniqueIndex = "ux_students_registration_no";
    public const string PaidAmountRangeCheck = "ck_students_paid_amount_range";

    public void Configure(EntityTypeBuilder<Student> builder)
    {
        builder.ToTable("students", t =>
        {
            t.HasCheckConstraint("ck_students_discount_percent_range", "discount_percent BETWEEN 0 AND 100");
            t.HasCheckConstraint("ck_students_totals",
                "total_fee >= 0 AND total_discount BETWEEN 0 AND total_fee AND total_payable = total_fee - total_discount");
            // The ledger's last line of defence: paid can never exceed payable or go negative (BR-07).
            t.HasCheckConstraint(PaidAmountRangeCheck, "paid_amount BETWEEN 0 AND total_payable");
            t.HasCheckConstraint("ck_students_registration_no_format", "registration_no ~ '^[0-9]{10}$'");
            t.HasCheckConstraint("ck_students_mobile_format", "mobile ~ '^01[3-9][0-9]{8}$'");
        });

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.RegistrationNo).HasMaxLength(RegistrationNumber.Length).IsFixedLength().IsRequired();
        builder.Property(s => s.Name).HasMaxLength(Student.NameMaxLength).IsRequired();
        builder.Property(s => s.Mobile).HasMaxLength(11).IsRequired();
        builder.Property(s => s.DiscountPercent).HasPrecision(5, 2);
        builder.Property(s => s.PaidAmount).HasDefaultValue(0L);
        builder.Property(s => s.Due).HasComputedColumnSql("total_payable - paid_amount", stored: true);

        builder.HasOne<AcademicProgram>().WithMany().HasForeignKey(s => s.ProgramId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Branch>().WithMany().HasForeignKey(s => s.AdmissionBranchId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(s => s.Courses).WithOne().HasForeignKey(c => c.StudentId).OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(s => s.Courses).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(s => s.RegistrationNo).IsUnique().HasDatabaseName(RegistrationNoUniqueIndex);
        // Duplicate-mobile warning (FR-AD-08) and the due report's branch/program filter.
        builder.HasIndex(s => new { s.ProgramId, s.Mobile }).HasDatabaseName("ix_students_program_id_mobile");
        builder.HasIndex(s => new { s.AdmissionBranchId, s.ProgramId }).HasDatabaseName("ix_students_admission_branch_id_program_id");
        builder.HasIndex(s => s.Due).HasDatabaseName("ix_students_due");
        builder.HasIndex(s => s.AdmittedAt).HasDatabaseName("ix_students_admitted_at");
        // Trigram indexes on lower(name) and mobile for partial search (NFR-06): raw SQL in the migration.
    }
}

internal sealed class StudentCourseConfiguration : IEntityTypeConfiguration<StudentCourse>
{
    public void Configure(EntityTypeBuilder<StudentCourse> builder)
    {
        builder.ToTable("student_courses", t =>
        {
            t.HasCheckConstraint("ck_student_courses_amounts",
                $"fee BETWEEN 0 AND {Course.MaxFee} AND discount BETWEEN 0 AND fee AND payable = fee - discount");
        });

        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.CourseName).HasMaxLength(Course.NameMaxLength).IsRequired();
        builder.HasOne<Course>().WithMany().HasForeignKey(c => c.CourseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(c => new { c.StudentId, c.CourseId }).IsUnique().HasDatabaseName("ux_student_courses_student_id_course_id");
        builder.HasIndex(c => c.CourseId).HasDatabaseName("ix_student_courses_course_id");
    }
}

internal sealed class BranchRegistrationCounterConfiguration : IEntityTypeConfiguration<BranchRegistrationCounter>
{
    public const string SerialRangeCheck = "ck_branch_registration_counters_last_serial_range";

    public void Configure(EntityTypeBuilder<BranchRegistrationCounter> builder)
    {
        builder.ToTable("branch_registration_counters", t =>
        {
            t.HasCheckConstraint(SerialRangeCheck, $"last_serial BETWEEN 1 AND {RegistrationNumber.MaxSerial}");
            t.HasCheckConstraint("ck_branch_registration_counters_year_range", "year BETWEEN 2000 AND 2099");
        });

        builder.HasKey(c => new { c.BranchId, c.Year });
        builder.HasOne<Branch>().WithMany().HasForeignKey(c => c.BranchId).OnDelete(DeleteBehavior.Restrict);
    }
}
