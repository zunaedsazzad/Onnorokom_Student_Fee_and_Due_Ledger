using FeeLedger.Api.Infrastructure;
using FeeLedger.Application.Features.Branches;

namespace FeeLedger.Api.Endpoints;

/// <summary>Branch setup (FR-BR-01..04).</summary>
internal sealed class BranchEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var branches = app.MapGroup("/branches").WithTags("Branches");

        branches.MapPost("/", async (CreateBranchRequest request, CreateBranchHandler handler, CancellationToken ct) =>
            {
                var branch = await handler.HandleAsync(request, ct);
                return TypedResults.Created($"/branches/{branch.Id}", branch);
            })
            .WithName("CreateBranch")
            .WithValidation<CreateBranchRequest>()
            .ProducesProblem(StatusCodes.Status409Conflict);

        branches.MapGet("/", async (ListBranchesHandler handler, CancellationToken ct) =>
                TypedResults.Ok(await handler.HandleAsync(ct)))
            .WithName("ListBranches");

        branches.MapGet("/{id:guid}", async (Guid id, GetBranchHandler handler, CancellationToken ct) =>
                TypedResults.Ok(await handler.HandleAsync(id, ct)))
            .WithName("GetBranch")
            .ProducesProblem(StatusCodes.Status404NotFound);
    }
}
