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

        // The branch's cashier list (EX-02): who can be named on a payment or reversal.
        branches.MapGet("/{id:guid}/cashiers", async (Guid id, ListCashiersHandler handler, CancellationToken ct) =>
                TypedResults.Ok(await handler.HandleAsync(id, ct)))
            .WithName("ListCashiers")
            .ProducesProblem(StatusCodes.Status404NotFound);

        branches.MapPost("/{id:guid}/cashiers",
                async (Guid id, CreateCashierRequest request, CreateCashierHandler handler, CancellationToken ct) =>
                {
                    var cashier = await handler.HandleAsync(id, request, ct);
                    return TypedResults.Created($"/branches/{id}/cashiers", cashier);
                })
            .WithName("CreateCashier")
            .WithValidation<CreateCashierRequest>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }
}
