using FeeLedger.Domain.Common;

namespace FeeLedger.Domain.Audit;

/// <summary>
/// One row written to the database, recorded for HQ audits and disputes (EX-10): what changed, when,
/// by whom when known, and the old and new values. Written by the save pipeline in the same
/// transaction as the change itself, so the log and the data can never disagree. Append-only.
/// </summary>
public sealed class AuditEntry : Entity
{
    public const int EntityTypeMaxLength = 64;
    public const int ActorMaxLength = 100;

    public const string Created = "Created";
    public const string Updated = "Updated";

    private AuditEntry() { } // EF Core

    public DateTimeOffset At { get; private set; }

    /// <summary><see cref="Created"/> or <see cref="Updated"/>; nothing in this system is ever deleted.</summary>
    public string Action { get; private set; } = null!;

    /// <summary>The kind of row, e.g. <c>Payment</c>, <c>Student</c>, <c>Course</c>.</summary>
    public string EntityType { get; private set; } = null!;

    public Guid EntityId { get; private set; }

    /// <summary>The cashier named on the payment or reversal in the same save; null for office actions.</summary>
    public string? Actor { get; private set; }

    /// <summary>
    /// JSON object of field → value for a new row, or field → <c>{ "old": …, "new": … }</c> for a change.
    /// </summary>
    public string Changes { get; private set; } = null!;

    public static AuditEntry Record(DateTimeOffset at, string action, string entityType, Guid entityId, string? actor,
        string changes) => new()
        {
            At = at,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            Actor = actor,
            Changes = changes,
        };
}
