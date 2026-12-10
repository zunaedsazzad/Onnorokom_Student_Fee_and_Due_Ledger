using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using FeeLedger.Application.Common.Errors;
using FeeLedger.Domain.Ledger;

namespace FeeLedger.Application.Common.Idempotency;

/// <summary>
/// Rules for the <c>Idempotency-Key</c> header on money writes (FR-PY-08). The key is required:
/// without it a retried request could charge twice, so the API refuses to guess.
/// </summary>
public static class IdempotencyKey
{
    public const string HeaderName = "Idempotency-Key";

    /// <summary>Response header set to <c>true</c> when the body is a replay of an earlier request.</summary>
    public const string ReplayedHeaderName = "Idempotent-Replayed";

    /// <summary>1–64 visible ASCII characters, e.g. a UUID.</summary>
    public static bool IsValid(string? key) =>
        key is { Length: > 0 and <= Payment.IdempotencyKeyMaxLength } && key.All(c => c is > ' ' and <= '~');

    public static BadRequestException Required() => new(
        $"The {HeaderName} header is required: send a new unique value (for example a UUID) with each payment or reversal, " +
        $"and the same value again only when retrying that request. It must be 1–{Payment.IdempotencyKeyMaxLength} " +
        "visible characters without spaces.",
        ErrorCodes.IdempotencyKeyRequired);

    public static BusinessRuleException Reused() => new(
        $"This {HeaderName} was already used for a different request. Use a new key for a new payment or reversal.",
        ErrorCodes.IdempotencyKeyReused);

    /// <summary>
    /// SHA-256 of the request's meaning, as lowercase hex. Instants are compared as UTC ticks, so
    /// <c>12:00+06:00</c> and <c>06:00Z</c> are the same request.
    /// </summary>
    public static string Fingerprint(params object?[] parts)
    {
        ArgumentNullException.ThrowIfNull(parts);
        var canonical = string.Join('|', parts.Select(part => part switch
        {
            null => "-",
            DateTimeOffset instant => instant.UtcTicks.ToString(CultureInfo.InvariantCulture),
            Guid id => id.ToString("N"),
            IFormattable value => value.ToString(null, CultureInfo.InvariantCulture),
            _ => part.ToString(),
        }));
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
    }
}
