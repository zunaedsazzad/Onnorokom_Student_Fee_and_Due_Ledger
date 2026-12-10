using FeeLedger.Domain.Programs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FeeLedger.Infrastructure.Persistence.Configurations;

internal sealed class ProgramConfiguration : IEntityTypeConfiguration<AcademicProgram>
{
    // Expression index lower(name), created with raw SQL in the migration (see BranchConfiguration).
    public const string NameUniqueIndex = "ux_programs_name_lower";

    public void Configure(EntityTypeBuilder<AcademicProgram> builder)
    {
        builder.ToTable("programs");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.Name).HasMaxLength(AcademicProgram.NameMaxLength).IsRequired();

        builder.HasMany(p => p.Courses)
            .WithOne()
            .HasForeignKey(c => c.ProgramId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(p => p.Courses).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class CourseConfiguration : IEntityTypeConfiguration<Course>
{
    // Expression index (program_id, lower(name)), created with raw SQL in the migration.
    public const string NameUniqueIndex = "ux_courses_program_id_name_lower";
    public const string FeeRangeCheck = "ck_courses_fee_range";

    public void Configure(EntityTypeBuilder<Course> builder)
    {
        builder.ToTable("courses", t => t.HasCheckConstraint(FeeRangeCheck, $"fee BETWEEN 0 AND {Course.MaxFee}"));
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Name).HasMaxLength(Course.NameMaxLength).IsRequired();

        // Optimistic concurrency on PostgreSQL's xmin system column: two simultaneous fee changes
        // cannot both write history based on the same old fee.
        builder.Property<uint>("Version").IsRowVersion();

        builder.HasIndex(c => new { c.ProgramId, c.Position }).IsUnique().HasDatabaseName("ux_courses_program_id_position");
    }
}

internal sealed class CourseFeeChangeConfiguration : IEntityTypeConfiguration<CourseFeeChange>
{
    public void Configure(EntityTypeBuilder<CourseFeeChange> builder)
    {
        builder.ToTable("course_fee_changes", t =>
        {
            t.HasCheckConstraint("ck_course_fee_changes_fees_range",
                $"old_fee BETWEEN 0 AND {Course.MaxFee} AND new_fee BETWEEN 0 AND {Course.MaxFee}");
            t.HasCheckConstraint("ck_course_fee_changes_fee_changed", "old_fee <> new_fee");
        });
        builder.HasKey(h => h.Id);
        builder.Property(h => h.Id).ValueGeneratedNever();
        builder.HasOne<Course>().WithMany().HasForeignKey(h => h.CourseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(h => new { h.CourseId, h.ChangedAt }).HasDatabaseName("ix_course_fee_changes_course_id_changed_at");
    }
}
