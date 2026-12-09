using FeeLedger.Application.Common.Errors;
using FeeLedger.Domain.Common;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace FeeLedger.Api.Infrastructure;

/// <summary>
/// Converts every exception into RFC 7807 problem+json with a machine <c>code</c> and a
/// plain-language <c>detail</c> the UI can show as-is (FR-UI-04).
/// </summary>
internal sealed class GlobalExceptionHandler(IProblemDetailsService problemDetails, ILogger<GlobalExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (status, code, title, detail, errors) = Map(exception);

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
            ConflictException e => (StatusCodes.Status409Conflict, e.Code, "Conflict", e.Message, null),
            BusinessRuleException e => (StatusCodes.Status422UnprocessableEntity, e.Code, "Business rule violated", e.Message, e.Errors),
            DomainException e => (StatusCodes.Status422UnprocessableEntity, e.Code, "Business rule violated", e.Message, null),
            BadHttpRequestException e => (e.StatusCode, ErrorCodes.BadRequest, "Bad request",
                "The request body is missing or malformed.", null),
            _ => (StatusCodes.Status500InternalServerError, ErrorCodes.InternalError, "Server error",
                "Something went wrong on the server. Please try again.", null),
        };

    private static Dictionary<string, string[]> ToErrorDictionary(ValidationException exception) =>
        exception.Errors
            .GroupBy(e => JsonNaming(e.PropertyName))
            .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).Distinct().ToArray());

    private static string JsonNaming(string propertyName) =>
        string.IsNullOrEmpty(propertyName) ? propertyName : char.ToLowerInvariant(propertyName[0]) + propertyName[1..];
}
