using FeeLedger.Api.Infrastructure;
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

        students.MapGet("/", async ([AsParameters] ListStudentsQuery query, ListStudentsHandler handler,
                CancellationToken ct) => TypedResults.Ok(await handler.HandleAsync(query, ct)))
            .WithName("ListStudents")
            .WithValidation<ListStudentsQuery>();

        students.MapGet("/{id:guid}", async (Guid id, GetStudentHandler handler, CancellationToken ct) =>
                TypedResults.Ok(await handler.HandleAsync(id, ct)))
            .WithName("GetStudent")
            .ProducesProblem(StatusCodes.Status404NotFound);
    }
}
