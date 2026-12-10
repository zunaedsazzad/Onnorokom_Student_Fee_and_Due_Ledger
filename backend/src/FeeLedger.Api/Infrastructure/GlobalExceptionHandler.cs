using System.Text.Json;
using FeeLedger.Api.Infrastructure.Json;
using FeeLedger.Application.Common.Errors;
using FeeLedger.Domain.Common;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace FeeLedger.Api.Infrastructure;

/// <summary>
/// Converts every exception into RFC 7807 problem+json with a machine <c>code</c> and a
/// plain-language <c>detail</c> the UI can show as-is (FR-UI-04). Infrastructure errors (e.g. a
/// unique violation from a race) are first translated by <see cref="IExceptionTranslator"/>.
/// </summary>
internal sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetails,
    IExceptionTranslator translator,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (status, code, title, detail, errors) = Map(translator.Translate(exception) ?? exception);

        if (status >= StatusCodes.Status500InternalServerError)
        {
            logger.LogError(exception, "Unhandled exception");
        }
        else
        {
            logger.LogInformation("Request failed with {StatusCode} {ErrorCode}: {Detail}", status, code, detail);
        }

        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = detail,
            Type = $"https://httpstatuses.io/{status}",
            Instance = httpContext.Request.Path,
        };
        problem.Extensions["code"] = code;
        if (errors is not null)
        {
            problem.Extensions["errors"] = errors;
        }

        httpContext.Response.StatusCode = status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
        });
    }

    private static (int Status, string Code, string Title, string Detail, IReadOnlyDictionary<string, string[]>? Errors) Map(Exception exception) =>
        exception switch
        {
            ValidationException ve => (StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, "Validation failed",
                "One or more fields are invalid.", ToErrorDictionary(ve)),
            BadRequestException e => (StatusCodes.Status400BadRequest, e.Code, "Bad request", e.Message, e.Errors),
            NotFoundException e => (StatusCodes.Status404NotFound, e.Code, "Not found", e.Message, null),
            ConflictException e => (StatusCodes.Status409Conflict, e.Code, "Conflict", e.Message, e.Errors),
            BusinessRuleException e => (StatusCodes.Status422UnprocessableEntity, e.Code, "Business rule violated", e.Message, e.Errors),
            DomainException e => (StatusCodes.Status422UnprocessableEntity, e.Code, "Business rule violated", e.Message, null),
            // Syntax errors: System.Text.Json wraps the reader's JsonException inside its own.
            BadHttpRequestException { InnerException: JsonException { InnerException: JsonException } } => (
                StatusCodes.Status400BadRequest, ErrorCodes.BadRequest, "Bad request", "The request body is not valid JSON.", null),
            BadHttpRequestException { InnerException: JsonException json } => (StatusCodes.Status400BadRequest,
                ErrorCodes.ValidationFailed, "Validation failed", "One or more fields are invalid.", ToErrorDictionary(json)),
            BadHttpRequestException { StatusCode: StatusCodes.Status413PayloadTooLarge } => (
                StatusCodes.Status413PayloadTooLarge, ErrorCodes.RequestTooLarge, "Request too large",
                $"The request is larger than the {RequestHardeningMiddleware.MaxRequestBodyBytes / 1024} KB limit.", null),
            BadHttpRequestException e => (e.StatusCode, ErrorCodes.BadRequest, "Bad request",
                "The request is missing data or is not in the expected format.", null),
            _ => (StatusCodes.Status500InternalServerError, ErrorCodes.InternalError, "Server error",
                "Something went wrong on the server. Please try again.", null),
        };

    private static Dictionary<string, string[]> ToErrorDictionary(ValidationException exception) =>
        exception.Errors
            .GroupBy(e => FieldPath.ToCamelCase(e.PropertyName))
            .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).Distinct().ToArray());

    /// <summary>Malformed JSON or a wrong type becomes a field error keyed by the JSON path.</summary>
    private static Dictionary<string, string[]> ToErrorDictionary(JsonException exception)
    {
        var field = FieldPath.FromJsonPath(exception.Path);
        var message = exception is ReadableJsonException ? exception.Message : "This value is not valid.";
        return new Dictionary<string, string[]> { [field] = [message] };
    }
}
