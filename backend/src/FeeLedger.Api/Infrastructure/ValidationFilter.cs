using FluentValidation;

namespace FeeLedger.Api.Infrastructure;

/// <summary>
/// Validates the <typeparamref name="TRequest"/> argument with its FluentValidation validator before
/// the handler runs. Failures surface as 400 <c>VALIDATION_FAILED</c> with per-field messages.
/// </summary>
internal sealed class ValidationFilter<TRequest> : IEndpointFilter
    where TRequest : class
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var request = context.Arguments.OfType<TRequest>().FirstOrDefault();
        if (request is not null)
        {
            var validator = context.HttpContext.RequestServices.GetService<IValidator<TRequest>>()
                ?? throw new InvalidOperationException($"No validator is registered for {typeof(TRequest).Name}.");

            var result = await validator.ValidateAsync(request, context.HttpContext.RequestAborted);
            if (!result.IsValid)
            {
                throw new ValidationException(result.Errors);
            }
        }

        return await next(context);
    }
}

internal static class ValidationFilterExtensions
{
    /// <summary>Adds request validation for the endpoint's <typeparamref name="TRequest"/> body.</summary>
    public static RouteHandlerBuilder WithValidation<TRequest>(this RouteHandlerBuilder builder)
        where TRequest : class =>
        builder.AddEndpointFilter<ValidationFilter<TRequest>>().ProducesValidationProblem();
}
