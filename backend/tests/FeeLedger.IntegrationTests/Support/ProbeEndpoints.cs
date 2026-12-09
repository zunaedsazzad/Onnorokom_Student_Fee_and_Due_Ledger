using FeeLedger.Api.Endpoints;
using FeeLedger.Api.Infrastructure;
using FeeLedger.Application.Common.Errors;
using FeeLedger.Application.Common.Paging;
using FeeLedger.Application.Common.Validation;
using FeeLedger.Infrastructure.Persistence;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace FeeLedger.IntegrationTests.Support;

/// <summary>Test-only routes that drive the shared error, validation, JSON and clock plumbing.</summary>
internal sealed class ProbeEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var probe = app.MapGroup("/_probe");

        probe.MapPost("/validation", (ProbeRequest request) => TypedResults.Ok(request))
            .WithValidation<ProbeRequest>();

        probe.MapGet("/conflict", IResult () => throw new ConflictException("Probe already exists.", "PROBE_TAKEN"));

        probe.MapGet("/crash", IResult () => throw new InvalidOperationException("secret internal detail"));

        probe.MapPost("/unique", async (int value, FeeLedgerDbContext db, CancellationToken ct) =>
        {
            await db.Database.ExecuteSqlRawAsync(
                "CREATE TABLE IF NOT EXISTS probe_unique (value int CONSTRAINT ux_probe_unique_value UNIQUE)", ct);
            await db.Database.ExecuteSqlAsync($"INSERT INTO probe_unique (value) VALUES ({value})", ct);
            return TypedResults.Ok();
        });

        probe.MapGet("/clock", (TimeProvider clock) => TypedResults.Ok(new ClockResponse(clock.GetUtcNow())));

        probe.MapGet("/paging", (int? page, int? size) => TypedResults.Ok(new PageRequest(page, size)));
    }
}

public sealed record ProbeRequest(decimal Amount, decimal DiscountPercent, string? Mobile, DateTimeOffset? ReceivedAt);

public sealed record ClockResponse(DateTimeOffset Now);

public sealed class ProbeRequestValidator : AbstractValidator<ProbeRequest>
{
    public ProbeRequestValidator()
    {
        RuleFor(x => x.Amount).GreaterThan(0).WholeTaka();
        RuleFor(x => x.DiscountPercent).InclusiveBetween(0, 100).MaxTwoDecimals();
        RuleFor(x => x.Mobile).NotEmpty().BangladeshiMobile();
    }
}
