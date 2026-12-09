namespace FeeLedger.Application.Common.Errors;

/// <summary>Stable machine-readable error codes returned in the problem+json <c>code</c> field.</summary>
public static class ErrorCodes
{
    public const string ValidationFailed = "VALIDATION_FAILED";
    public const string BadRequest = "BAD_REQUEST";
    public const string NotFound = "NOT_FOUND";
    public const string Conflict = "CONFLICT";
    public const string BusinessRuleViolated = "BUSINESS_RULE_VIOLATED";
    public const string InternalError = "INTERNAL_ERROR";
}
