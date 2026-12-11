using System.Text.Json;
using FeeLedger.Application.Common;
using FeeLedger.Application.Common.Abstractions;
using FeeLedger.Application.Common.Paging;
using FeeLedger.Domain.Audit;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace FeeLedger.Application.Features.Audit;

/// <summary><c>GET /audit-log</c> query: optionally one kind of row and/or one row, newest first.</summary>
public sealed record ListAuditLogQuery(string? EntityType = null, Guid? EntityId = null, int? Page = null, int? Size = null);

public sealed class ListAuditLogQueryValidator : AbstractValidator<ListAuditLogQuery>
{
    public ListAuditLogQueryValidator() =>
        RuleFor(x => x.EntityType).MaximumLength(AuditEntry.EntityTypeMaxLength)
            .WithMessage($"Entity type can be at most {AuditEntry.EntityTypeMaxLength} characters.");
}

/// <summary>One audit row; <see cref="Changes"/> is the stored JSON object as it was written.</summary>
public sealed record AuditEntryResponse(
    Guid Id,
    DateTimeOffset At,
    string Action,
    string EntityType,
    Guid EntityId,
    string? Actor,
    JsonElement Changes);

/// <summary>Reads the audit log (EX-10). There is no endpoint that writes or edits it.</summary>
public sealed class ListAuditLogHandler(IAppDbContext db) : IHandler
{
    public async Task<PagedResult<AuditEntryResponse>> HandleAsync(ListAuditLogQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        var rows = db.AuditEntries.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.EntityType))
        {
            var type = query.EntityType.Trim();
            rows = rows.Where(a => a.EntityType == type);
        }

        if (query.EntityId is { } id)
        {
            rows = rows.Where(a => a.EntityId == id);
        }

        var page = await rows
            .OrderByDescending(a => a.At).ThenByDescending(a => a.Id)
            .ToPagedResultAsync(new PageRequest(query.Page, query.Size), ct).ConfigureAwait(false);

        return new PagedResult<AuditEntryResponse>(
            [.. page.Items.Select(a => new AuditEntryResponse(a.Id, a.At, a.Action, a.EntityType, a.EntityId, a.Actor,
                JsonDocument.Parse(a.Changes).RootElement.Clone()))],
            page.Page, page.Size, page.TotalItems);
    }
}
