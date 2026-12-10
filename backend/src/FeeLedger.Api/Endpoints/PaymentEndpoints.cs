using FeeLedger.Api.Infrastructure;
using FeeLedger.Application.Common.Idempotency;
using FeeLedger.Application.Features.Payments;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace FeeLedger.Api.Endpoints;

/// <summary>
/// Taking payments and reading receipts (FR-PY, FR-RC). There is deliberately no PUT, PATCH or
/// DELETE: payments are append-only and a mistake is reversed instead (FR-PY-06).
/// </summary>
internal sealed class PaymentEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        app.MapPost("/students/{studentId:guid}/payments", RecordAsync)
            .WithTags("Payments")
            .WithName("RecordPayment")
            .RequireIdempotencyKey()
            .WithValidation<RecordPaymentRequest>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        app.MapGet("/payments/{id:guid}", async (Guid id, GetReceiptHandler handler, CancellationToken ct) =>
                TypedResults.Ok(await handler.HandleAsync(id, ct)))
            .WithTags("Payments")
            .WithName("GetReceipt")
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    /// <summary>201 with <c>Location</c> for a new payment; 200 with the original body for a replay.</summary>
    private static async Task<Results<Created<RecordPaymentResponse>, Ok<RecordPaymentResponse>>> RecordAsync(
        Guid studentId,
        RecordPaymentRequest request,
        // Optional at binding so a missing header reaches IdempotencyKeyFilter and gets its specific 400.
        [FromHeader(Name = IdempotencyKey.HeaderName)] string? idempotencyKey,
        RecordPaymentHandler handler,
        HttpContext http,
        CancellationToken ct)
    {
        var outcome = await handler.HandleAsync(studentId, idempotencyKey!, request, ct);
        if (outcome.Replayed)
        {
            http.Response.Headers[IdempotencyKey.ReplayedHeaderName] = "true";
            return TypedResults.Ok(outcome.Response);
        }

        return TypedResults.Created($"/payments/{outcome.Response.Payment.Id}", outcome.Response);
    }
}
