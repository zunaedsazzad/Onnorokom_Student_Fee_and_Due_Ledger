using FeeLedger.Application.Common.Errors;
using FeeLedger.Application.Features.Reports;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FeeLedger.Api.Endpoints;

/// <summary>The daily collection report (FR-CL-01..07) and the branch due report (FR-DR-01..05).</summary>
internal sealed class ReportEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        app.MapGet("/branches/{branchId:guid}/collections", GetCollectionsAsync)
            .WithTags("Reports")
            .WithName("GetCollectionReport")
            .Produces(StatusCodes.Status200OK, contentType: CollectionCsv.ContentType)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapGet("/branches/{branchId:guid}/due-report",
                async (Guid branchId, string? asOf, GetDueReportHandler handler, CancellationToken ct) =>
                    TypedResults.Ok(await handler.HandleAsync(branchId, asOf, ct)))
            .WithTags("Reports")
            .WithName("GetDueReport")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    /// <summary><c>?date=YYYY-MM-DD</c> (default: today in Dhaka); <c>&amp;format=csv</c> downloads a file.</summary>
    private static async Task<Results<Ok<CollectionReportResponse>, FileContentHttpResult>> GetCollectionsAsync(
        Guid branchId,
        string? date,
        string? format,
        GetCollectionReportHandler handler,
        CancellationToken ct)
    {
        var csv = format switch
        {
            null or "" or "json" => false,
            "csv" => true,
            _ => throw new BadRequestException("Format must be json or csv.", ErrorCodes.ValidationFailed,
                new Dictionary<string, string[]>(StringComparer.Ordinal) { ["format"] = ["Format must be json or csv."] }),
        };

        var report = await handler.HandleAsync(branchId, date, ct);
        return csv
            ? TypedResults.File(CollectionCsv.ToBytes(report), CollectionCsv.ContentType, CollectionCsv.FileName(report))
            : TypedResults.Ok(report);
    }
}
