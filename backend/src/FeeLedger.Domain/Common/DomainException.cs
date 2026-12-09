namespace FeeLedger.Domain.Common;

/// <summary>
/// Raised when a domain invariant (a business rule, BR-xx) is violated.
/// <see cref="Code"/> is a stable machine-readable code surfaced to API clients.
/// </summary>
public class DomainException : Exception
{
    public DomainException(string code, string message) : base(message) => Code = code;

    public DomainException() : this("DOMAIN_RULE_VIOLATION", "A business rule was violated.") { }

    public DomainException(string message) : this("DOMAIN_RULE_VIOLATION", message) { }

    public DomainException(string message, Exception innerException) : base(message, innerException)
        => Code = "DOMAIN_RULE_VIOLATION";

    public string Code { get; }
}
