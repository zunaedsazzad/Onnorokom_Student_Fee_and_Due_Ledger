using FeeLedger.Domain.Branches;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FeeLedger.Infrastructure.Persistence.Configurations;

internal sealed class CashierConfiguration : IEntityTypeConfiguration<Cashier>
{
    /// <summary>One name per branch, ignoring case: an expression index made in the migration with raw SQL.</summary>
    public const string NameUniqueIndex = "ux_cashiers_branch_id_name_lower";

    public void Configure(EntityTypeBuilder<Cashier> builder)
    {
        builder.ToTable("cashiers");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Name).HasMaxLength(Cashier.NameMaxLength).IsRequired();
        builder.HasOne<Branch>().WithMany().HasForeignKey(c => c.BranchId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(c => c.BranchId).HasDatabaseName("ix_cashiers_branch_id");
    }
}
