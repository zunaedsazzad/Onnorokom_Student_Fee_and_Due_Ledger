using FeeLedger.Application.Common.Csv;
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

        app.MapGet("/branches/{branchId:guid}/due-report", GetDueReportAsync)
            .WithTags("Reports")
            .WithName("GetDueReport")
            .Produces(StatusCodes.Status200OK, contentType: CsvFile.ContentType)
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
        var csv = CsvFile.IsRequested(format);
        var report = await handler.HandleAsync(branchId, date, ct);
        return csv
            ? TypedResults.File(CollectionCsv.ToBytes(report), CollectionCsv.ContentType, CollectionCsv.FileName(report))
            : TypedResults.Ok(report);
    }

    /// <summary><c>?asOf=YYYY-MM-DD</c> (default: now); <c>&amp;format=csv</c> downloads a file (EX-12).</summary>
    private static async Task<Results<Ok<DueReportResponse>, FileContentHttpResult>> GetDueReportAsync(
        Guid branchId,
        string? asOf,
        string? format,
        GetDueReportHandler handler,
        CancellationToken ct)
    {
        var csv = CsvFile.IsRequested(format);
        var report = await handler.HandleAsync(branchId, asOf, ct);
        return csv
            ? TypedResults.File(ExportCsv.DueReport(report), CsvFile.ContentType, ExportCsv.DueReportFileName(report))
            : TypedResults.Ok(report);
    }
}
