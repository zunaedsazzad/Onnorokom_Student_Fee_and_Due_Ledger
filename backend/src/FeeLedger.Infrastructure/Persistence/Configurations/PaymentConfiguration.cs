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
    public const string TransactionUniqueIndex = "ux_payments_method_transaction_id";

    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("payments", t =>
        {
            t.HasCheckConstraint("ck_payments_amount_positive", "amount > 0");
            t.HasCheckConstraint("ck_payments_due_after_not_negative", "due_after >= 0");
            t.HasCheckConstraint("ck_payments_serial_range", $"serial BETWEEN 1 AND {BranchReceiptCounter.MaxSerial}");
            t.HasCheckConstraint("ck_payments_receipt_no_format", "receipt_no ~ '^[0-9]{10}$'");
            t.HasCheckConstraint("ck_payments_received_before_recorded", "received_at <= recorded_at");
            t.HasCheckConstraint("ck_payments_method",
                $"method IN ({string.Join(", ", PaymentMethod.All.Select(m => $"'{m}'"))})");
            // Cash has no transaction id; every other method must have one (EX-03).
            t.HasCheckConstraint("ck_payments_transaction_id",
                $"(method = '{PaymentMethod.Cash}') = (transaction_id IS NULL)");
        });

        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.ReceiptNo).HasMaxLength(ReceiptNumber.Length).IsFixedLength().IsRequired();
        builder.Property(p => p.IdempotencyKey).HasMaxLength(Payment.IdempotencyKeyMaxLength).IsRequired();
        builder.Property(p => p.RequestFingerprint).HasMaxLength(Payment.FingerprintLength).IsFixedLength().IsRequired();

        builder.Property(p => p.Method).HasMaxLength(16).HasDefaultValue(PaymentMethod.Cash).IsRequired();
        builder.Property(p => p.TransactionId).HasMaxLength(PaymentMethod.TransactionIdMaxLength);
        builder.Property(p => p.CashierName).HasMaxLength(Cashier.NameMaxLength);

        builder.HasOne<Cashier>().WithMany().HasForeignKey(p => p.CashierId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Student>().WithMany().HasForeignKey(p => p.StudentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Branch>().WithMany().HasForeignKey(p => p.BranchId).OnDelete(DeleteBehavior.Restrict);

        // Receipts are unique twice over: as text and as (branch, serial). Either catches a counter bug.
        builder.HasIndex(p => p.ReceiptNo).IsUnique().HasDatabaseName(ReceiptNoUniqueIndex);
        builder.HasIndex(p => new { p.BranchId, p.Serial }).IsUnique().HasDatabaseName(BranchSerialUniqueIndex);
        // The permanent record of every key (Redis only keeps 24 h): a reused key is always found here.
        builder.HasIndex(p => p.IdempotencyKey).IsUnique().HasDatabaseName(IdempotencyKeyUniqueIndex);
        // One provider transaction pays one receipt: a reused bKash TrxID is a mistake or a fraud.
        builder.HasIndex(p => new { p.Method, p.TransactionId }).IsUnique()
            .HasFilter("transaction_id IS NOT NULL").HasDatabaseName(TransactionUniqueIndex);
        builder.HasIndex(p => p.StudentId).HasDatabaseName("ix_payments_student_id");
        // The daily collection report reads one branch's Dhaka day as a range (P8, BR-13).
        builder.HasIndex(p => new { p.BranchId, p.ReceivedAt }).HasDatabaseName("ix_payments_branch_id_received_at");
    }
}
