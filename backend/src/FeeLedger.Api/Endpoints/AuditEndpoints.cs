using FeeLedger.Api.Infrastructure;
using FeeLedger.Application.Features.Audit;
using Microsoft.AspNetCore.Mvc;

namespace FeeLedger.Api.Endpoints;

/// <summary>The audit log (EX-10): read-only, newest first.</summary>
internal sealed class AuditEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder app) =>
        app.MapGet("/audit-log", async ([AsParameters] ListAuditLogQuery query, ListAuditLogHandler handler,
                CancellationToken ct) => TypedResults.Ok(await handler.HandleAsync(query, ct)))
            .WithTags("Audit")
            .WithName("ListAuditLog")
            .WithValidation<ListAuditLogQuery>();
}
