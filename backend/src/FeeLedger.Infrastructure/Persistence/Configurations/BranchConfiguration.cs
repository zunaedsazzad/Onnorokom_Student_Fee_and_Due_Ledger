using FeeLedger.Domain.Branches;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FeeLedger.Infrastructure.Persistence.Configurations;

internal sealed class BranchConfiguration : IEntityTypeConfiguration<Branch>
{
    // Constraint names are mapped to API errors in ConstraintErrors; keep them in sync.
    public const string NameUniqueIndex = "ux_branches_name_lower";
    public const string CodeUniqueIndex = "ux_branches_code";
    public const string CodeRangeCheck = "ck_branches_code_range";

    public void Configure(EntityTypeBuilder<Branch> builder)
    {
        builder.ToTable("branches", t => t.HasCheckConstraint(CodeRangeCheck,
            $"code BETWEEN {BranchCode.Min} AND {BranchCode.Max}"));

        builder.HasKey(b => b.Id);
        builder.Property(b => b.Id).ValueGeneratedNever();
        builder.Property(b => b.Name).HasMaxLength(Branch.NameMaxLength).IsRequired();
        builder.Property(b => b.Code).HasColumnType("smallint");
        builder.Property(b => b.CreatedAt);

        builder.HasIndex(b => b.Code).IsUnique().HasDatabaseName(CodeUniqueIndex);
        // Case-insensitive uniqueness is an expression index, lower(name): created in the migration
        // with raw SQL because EF Core cannot model expression indexes.

        builder.HasOne(b => b.ReceiptCounter)
            .WithOne()
            .HasForeignKey<BranchReceiptCounter>(c => c.BranchId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(b => b.ReceiptCounter).IsRequired();
    }
}

internal sealed class BranchReceiptCounterConfiguration : IEntityTypeConfiguration<BranchReceiptCounter>
{
    public const string SerialRangeCheck = "ck_branch_receipt_counters_last_serial_range";

    public void Configure(EntityTypeBuilder<BranchReceiptCounter> builder)
    {
        builder.ToTable("branch_receipt_counters", t => t.HasCheckConstraint(SerialRangeCheck,
            $"last_serial BETWEEN 0 AND {BranchReceiptCounter.MaxSerial}"));

        builder.HasKey(c => c.BranchId);
        builder.Property(c => c.BranchId).ValueGeneratedNever();
        builder.Property(c => c.LastSerial).HasDefaultValue(0L);
    }
}
