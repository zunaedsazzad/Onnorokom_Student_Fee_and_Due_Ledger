using FeeLedger.Domain.Audit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FeeLedger.Infrastructure.Persistence.Configurations;

internal sealed class AuditEntryConfiguration : IEntityTypeConfiguration<AuditEntry>
{
    public void Configure(EntityTypeBuilder<AuditEntry> builder)
    {
        builder.ToTable("audit_log", t =>
            t.HasCheckConstraint("ck_audit_log_action", $"action IN ('{AuditEntry.Created}', '{AuditEntry.Updated}')"));

        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.Action).HasMaxLength(16).IsRequired();
        builder.Property(a => a.EntityType).HasMaxLength(AuditEntry.EntityTypeMaxLength).IsRequired();
        builder.Property(a => a.Actor).HasMaxLength(AuditEntry.ActorMaxLength);
        builder.Property(a => a.Changes).HasColumnType("jsonb").IsRequired();

        // Newest first, optionally for one kind of row or one row.
        builder.HasIndex(a => a.At).IsDescending().HasDatabaseName("ix_audit_log_at");
        builder.HasIndex(a => new { a.EntityId, a.At }).HasDatabaseName("ix_audit_log_entity_id_at");
    }
}
