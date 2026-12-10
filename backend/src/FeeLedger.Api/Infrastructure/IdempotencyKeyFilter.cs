using FeeLedger.Application.Common.Idempotency;

namespace FeeLedger.Api.Infrastructure;

/// <summary>
/// Refuses a money write without a usable <c>Idempotency-Key</c> header (400
/// <c>IDEMPOTENCY_KEY_REQUIRED</c>). Runs before body validation: without a key nothing else matters.
/// </summary>
internal sealed class IdempotencyKeyFilter : IEndpointFilter
{
    public ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var values = context.HttpContext.Request.Headers[IdempotencyKey.HeaderName];
        if (values.Count != 1 || !IdempotencyKey.IsValid(values[0]))
        {
            throw IdempotencyKey.Required();
        }

        return next(context);
    }
}

internal static class IdempotencyKeyFilterExtensions
{
    public static RouteHandlerBuilder RequireIdempotencyKey(this RouteHandlerBuilder builder) =>
        builder.AddEndpointFilter<IdempotencyKeyFilter>();
}
