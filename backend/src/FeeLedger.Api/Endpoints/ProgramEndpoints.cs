using FeeLedger.Api.Infrastructure;
using FeeLedger.Application.Features.Programs;

namespace FeeLedger.Api.Endpoints;

/// <summary>Programs, courses and course fees (FR-PG-01..05).</summary>
internal sealed class ProgramEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var programs = app.MapGroup("/programs").WithTags("Programs");

        programs.MapPost("/", async (CreateProgramRequest request, CreateProgramHandler handler, CancellationToken ct) =>
            {
                var program = await handler.HandleAsync(request, ct);
                return TypedResults.Created($"/programs/{program.Id}", program);
            })
            .WithName("CreateProgram")
            .WithValidation<CreateProgramRequest>()
            .ProducesProblem(StatusCodes.Status409Conflict);

        programs.MapGet("/", async (ListProgramsHandler handler, CancellationToken ct) =>
                TypedResults.Ok(await handler.HandleAsync(ct)))
            .WithName("ListPrograms");

        programs.MapGet("/{id:guid}", async (Guid id, GetProgramHandler handler, CancellationToken ct) =>
                TypedResults.Ok(await handler.HandleAsync(id, ct)))
            .WithName("GetProgram")
            .ProducesProblem(StatusCodes.Status404NotFound);

        var courses = app.MapGroup("/courses").WithTags("Programs");

        courses.MapPatch("/{id:guid}", async (Guid id, ChangeCourseFeeRequest request, ChangeCourseFeeHandler handler,
                CancellationToken ct) => TypedResults.Ok(await handler.HandleAsync(id, request, ct)))
            .WithName("ChangeCourseFee")
            .WithValidation<ChangeCourseFeeRequest>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        courses.MapGet("/{id:guid}/fee-history", async (Guid id, GetCourseFeeHistoryHandler handler, CancellationToken ct) =>
                TypedResults.Ok(await handler.HandleAsync(id, ct)))
            .WithName("GetCourseFeeHistory")
            .ProducesProblem(StatusCodes.Status404NotFound);
    }
}
