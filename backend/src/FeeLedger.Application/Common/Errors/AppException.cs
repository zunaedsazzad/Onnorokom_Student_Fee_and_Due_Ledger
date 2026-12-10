namespace FeeLedger.Application.Common.Errors;

/// <summary>
/// Base type for expected, client-facing failures. The API maps each subtype to an HTTP status and
/// renders it as RFC 7807 problem+json with <see cref="Code"/> and the message as <c>detail</c>.
/// </summary>
public abstract class AppException : Exception
{
    protected AppException(string code, string message, IReadOnlyDictionary<string, string[]>? errors = null)
        : base(message)
    {
        Code = code;
        Errors = errors;
    }

    public string Code { get; }

    /// <summary>Optional field-level errors, keyed by camelCase field name.</summary>
    public IReadOnlyDictionary<string, string[]>? Errors { get; }
}

/// <summary>400 — request is malformed or fails validation.</summary>
public sealed class BadRequestException(string message, string code = ErrorCodes.BadRequest,
    IReadOnlyDictionary<string, string[]>? errors = null) : AppException(code, message, errors);

/// <summary>404 — the referenced resource does not exist.</summary>
public sealed class NotFoundException(string message, string code = ErrorCodes.NotFound)
    : AppException(code, message);

/// <summary>
/// 409 — the request conflicts with current state (duplicate, already reversed, ...). A duplicate
/// can name the field it collides on, so the UI shows the message next to that input.
/// </summary>
public sealed class ConflictException(string message, string code = ErrorCodes.Conflict,
    IReadOnlyDictionary<string, string[]>? errors = null) : AppException(code, message, errors)
{
    public static ConflictException ForField(string field, string message, string code) =>
        new(message, code, new Dictionary<string, string[]>(StringComparer.Ordinal) { [field] = [message] });
}

/// <summary>422 — well-formed request that breaks a business rule (e.g. amount exceeds due).</summary>
public sealed class BusinessRuleException(string message, string code = ErrorCodes.BusinessRuleViolated,
    IReadOnlyDictionary<string, string[]>? errors = null) : AppException(code, message, errors);
