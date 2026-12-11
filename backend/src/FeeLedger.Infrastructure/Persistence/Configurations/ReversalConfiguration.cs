using FeeLedger.Domain.Branches;
using FeeLedger.Domain.Ledger;
using FeeLedger.Domain.Students;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FeeLedger.Infrastructure.Persistence.Configurations;

internal sealed class ReversalConfiguration : IEntityTypeConfiguration<Reversal>
{
    /// <summary>One reversal per payment (BR-11): a second one is a 409, even if it slips past the handler.</summary>
    public const string PaymentUniqueIndex = "ux_reversals_payment_id";
    public const string IdempotencyKeyUniqueIndex = "ux_reversals_idempotency_key";

    public void Configure(EntityTypeBuilder<Reversal> builder)
    {
        builder.ToTable("reversals", t =>
        {
            t.HasCheckConstraint("ck_reversals_amount_positive", "amount > 0");
            t.HasCheckConstraint("ck_reversals_due_after_not_negative", "due_after >= 0");
            t.HasCheckConstraint("ck_reversals_reason_length",
                $"char_length(btrim(reason)) BETWEEN {Reversal.ReasonMinLength} AND {Reversal.ReasonMaxLength}");
        });

        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Reason).HasMaxLength(Reversal.ReasonMaxLength).IsRequired();
        builder.Property(r => r.IdempotencyKey).HasMaxLength(Payment.IdempotencyKeyMaxLength).IsRequired();
        builder.Property(r => r.RequestFingerprint).HasMaxLength(Payment.FingerprintLength).IsFixedLength().IsRequired();

        builder.HasOne<Payment>().WithOne().HasForeignKey<Reversal>(r => r.PaymentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Student>().WithMany().HasForeignKey(r => r.StudentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Branch>().WithMany().HasForeignKey(r => r.PaymentBranchId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Branch>().WithMany().HasForeignKey(r => r.ReversingBranchId).OnDelete(DeleteBehavior.Restrict);

        builder.Property(r => r.CashierName).HasMaxLength(Cashier.NameMaxLength);
        builder.HasOne<Cashier>().WithMany().HasForeignKey(r => r.CashierId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => r.PaymentId).IsUnique().HasDatabaseName(PaymentUniqueIndex);
        builder.HasIndex(r => r.IdempotencyKey).IsUnique().HasDatabaseName(IdempotencyKeyUniqueIndex);
        builder.HasIndex(r => r.StudentId).HasDatabaseName("ix_reversals_student_id");
        builder.HasIndex(r => r.ReversingBranchId).HasDatabaseName("ix_reversals_reversing_branch_id");
        // The collection report counts a reversal under the payment's branch on the reversal's Dhaka day (P8, BR-13).
        builder.HasIndex(r => new { r.PaymentBranchId, r.ReversedAt }).HasDatabaseName("ix_reversals_payment_branch_id_reversed_at");
        builder.HasIndex(r => r.ReversedAt).HasDatabaseName("ix_reversals_reversed_at");
    }
}
