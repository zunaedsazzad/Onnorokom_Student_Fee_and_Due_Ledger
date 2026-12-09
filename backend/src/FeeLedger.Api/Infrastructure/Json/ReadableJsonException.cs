using System.Text.Json;

namespace FeeLedger.Api.Infrastructure.Json;

/// <summary>
/// A JSON read error whose message is written for people and is safe to show in the UI.
/// Other <see cref="JsonException"/> messages (type names, byte positions) are replaced by a generic one.
/// </summary>
public sealed class ReadableJsonException : JsonException
{
    public ReadableJsonException() { }

    public ReadableJsonException(string message) : base(message) { }

    public ReadableJsonException(string message, Exception innerException) : base(message, innerException) { }
}
