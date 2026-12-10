using FeeLedger.Domain.Branches;
using FeeLedger.Domain.Ledger;
using FeeLedger.Domain.Students;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FeeLedger.Infrastructure.Persistence.Configurations;

internal sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public const string ReceiptNoUniqueIndex = "ux_payments_receipt_no";
    public const string BranchSerialUniqueIndex = "ux_payments_branch_id_serial";
    public const string IdempotencyKeyUniqueIndex = "ux_payments_idempotency_key";

    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("payments", t =>
        {
            t.HasCheckConstraint("ck_payments_amount_positive", "amount > 0");
            t.HasCheckConstraint("ck_payments_due_after_not_negative", "due_after >= 0");
            t.HasCheckConstraint("ck_payments_serial_range", $"serial BETWEEN 1 AND {BranchReceiptCounter.MaxSerial}");
            t.HasCheckConstraint("ck_payments_receipt_no_format", "receipt_no ~ '^[0-9]{10}$'");
            t.HasCheckConstraint("ck_payments_received_before_recorded", "received_at <= recorded_at");
        });

        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.ReceiptNo).HasMaxLength(ReceiptNumber.Length).IsFixedLength().IsRequired();
        builder.Property(p => p.IdempotencyKey).HasMaxLength(Payment.IdempotencyKeyMaxLength).IsRequired();
        builder.Property(p => p.RequestFingerprint).HasMaxLength(Payment.FingerprintLength).IsFixedLength().IsRequired();

        builder.HasOne<Student>().WithMany().HasForeignKey(p => p.StudentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Branch>().WithMany().HasForeignKey(p => p.BranchId).OnDelete(DeleteBehavior.Restrict);

        // Receipts are unique twice over: as text and as (branch, serial). Either catches a counter bug.
        builder.HasIndex(p => p.ReceiptNo).IsUnique().HasDatabaseName(ReceiptNoUniqueIndex);
        builder.HasIndex(p => new { p.BranchId, p.Serial }).IsUnique().HasDatabaseName(BranchSerialUniqueIndex);
        // The permanent record of every key (Redis only keeps 24 h): a reused key is always found here.
        builder.HasIndex(p => p.IdempotencyKey).IsUnique().HasDatabaseName(IdempotencyKeyUniqueIndex);
        builder.HasIndex(p => p.StudentId).HasDatabaseName("ix_payments_student_id");
        // The daily collection report reads one branch's Dhaka day as a range (P8, BR-13).
        builder.HasIndex(p => new { p.BranchId, p.ReceivedAt }).HasDatabaseName("ix_payments_branch_id_received_at");
    }
}
