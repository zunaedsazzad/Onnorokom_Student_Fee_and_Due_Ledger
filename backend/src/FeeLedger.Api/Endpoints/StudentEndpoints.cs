using FeeLedger.Api.Infrastructure;
using FeeLedger.Application.Common.Csv;
using FeeLedger.Application.Features.Reports;
using FeeLedger.Application.Features.Students;
using Microsoft.AspNetCore.Mvc;

namespace FeeLedger.Api.Endpoints;

/// <summary>Admission, the student list and the student ledger (FR-AD, FR-SL, FR-SD).</summary>
internal sealed class StudentEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var students = app.MapGroup("/students").WithTags("Students");

        students.MapPost("/", async (AdmitStudentRequest request, AdmitStudentHandler handler, CancellationToken ct) =>
            {
                var admission = await handler.HandleAsync(request, ct);
                return TypedResults.Created($"/students/{admission.Student.Id}", admission);
            })
            .WithName("AdmitStudent")
            .WithValidation<AdmitStudentRequest>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        // ?format=csv downloads every matching row (EX-12); without it, the paged JSON list.
        students.MapGet("/", async Task<IResult> ([AsParameters] ListStudentsQuery query, ListStudentsHandler handler,
                CancellationToken ct) => CsvFile.IsRequested(query.Format)
                    ? TypedResults.File(ExportCsv.Students(await handler.ExportAsync(query, ct)), CsvFile.ContentType,
                        "students.csv")
                    : TypedResults.Ok(await handler.HandleAsync(query, ct)))
            .WithName("ListStudents")
            .Produces(StatusCodes.Status200OK, contentType: CsvFile.ContentType)
            .WithValidation<ListStudentsQuery>();

        students.MapGet("/{id:guid}", async (Guid id, GetStudentHandler handler, CancellationToken ct) =>
                TypedResults.Ok(await handler.HandleAsync(id, ct)))
            .WithName("GetStudent")
            .ProducesProblem(StatusCodes.Status404NotFound);
    }
}
