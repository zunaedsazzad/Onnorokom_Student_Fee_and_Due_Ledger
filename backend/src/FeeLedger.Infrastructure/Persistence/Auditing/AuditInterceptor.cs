using System.Text.Json;
using FeeLedger.Domain.Audit;
using FeeLedger.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace FeeLedger.Infrastructure.Persistence.Auditing;

/// <summary>
/// Writes an <see cref="AuditEntry"/> for every row EF inserts or updates (EX-10), in the same
/// <c>SaveChanges</c> and so in the same transaction. Rows changed with raw SQL (the receipt and
/// registration counters) are counters, not facts, and are left out. Idempotency keys and request
/// fingerprints are left out of the values: they are plumbing, not business data.
/// </summary>
public sealed class AuditInterceptor(TimeProvider clock) : SaveChangesInterceptor
{
    private static readonly HashSet<string> Skipped = new(StringComparer.Ordinal)
    {
        "Id", "IdempotencyKey", "RequestFingerprint",
    };

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        AddEntries(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
        InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        AddEntries(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void AddEntries(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        context.ChangeTracker.DetectChanges();
        var entries = context.ChangeTracker.Entries<Entity>()
            .Where(e => e.Entity is not AuditEntry && e.State is EntityState.Added or EntityState.Modified)
            .ToList();
        if (entries.Count == 0)
        {
            return;
        }

        var at = clock.GetUtcNow();
        var actor = ActorOf(entries);
        foreach (var entry in entries)
        {
            var created = entry.State == EntityState.Added;
            var changes = created ? NewValues(entry) : ChangedValues(entry);
            if (changes.Count == 0)
            {
                continue;
            }

            context.Add(AuditEntry.Record(at, created ? AuditEntry.Created : AuditEntry.Updated,
                entry.Metadata.ClrType.Name, entry.Entity.Id, actor, JsonSerializer.Serialize(changes)));
        }
    }

    /// <summary>The cashier on a payment or reversal saved now; the student's balance change is theirs too.</summary>
    private static string? ActorOf(IEnumerable<EntityEntry<Entity>> entries) =>
        entries
            .Where(e => e.State == EntityState.Added)
            .Select(e => e.Metadata.FindProperty("CashierName") is { } p ? e.Property(p.Name).CurrentValue as string : null)
            .FirstOrDefault(name => !string.IsNullOrEmpty(name));

    private static Dictionary<string, object?> NewValues(EntityEntry entry) =>
        entry.Properties
            .Where(p => !Skipped.Contains(p.Metadata.Name) && !p.Metadata.IsShadowProperty())
            .ToDictionary(p => Camel(p.Metadata.Name), p => p.CurrentValue, StringComparer.Ordinal);

    private static Dictionary<string, object?> ChangedValues(EntityEntry entry) =>
        entry.Properties
            .Where(p => p.IsModified && !Skipped.Contains(p.Metadata.Name) && !Equals(p.OriginalValue, p.CurrentValue))
            .ToDictionary(p => Camel(p.Metadata.Name),
                p => (object?)new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    ["old"] = p.OriginalValue,
                    ["new"] = p.CurrentValue,
                },
                StringComparer.Ordinal);

    private static string Camel(string name) => char.ToLowerInvariant(name[0]) + name[1..];
}
