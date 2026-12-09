using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using FeeLedger.Domain.Time;

namespace FeeLedger.Api.Infrastructure.Json;

/// <summary>
/// Reads ISO-8601 timestamps only when they carry an explicit offset (so the server never guesses a
/// time zone) and writes every timestamp in Dhaka time, e.g. <c>2026-12-10T11:30:00+06:00</c> (BR-09).
/// </summary>
internal sealed partial class DhakaDateTimeOffsetConverter : JsonConverter<DateTimeOffset>
{
    private const string OutputFormat = "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFzzz";

    public override DateTimeOffset Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            throw new ReadableJsonException("Must be a date-time string such as 2026-12-10T11:30:00+06:00.");
        }

        var text = reader.GetString()!;
        if (!HasExplicitOffset().IsMatch(text) ||
            !DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var value))
        {
            throw new ReadableJsonException(
                "Must be a date-time with a time zone offset, such as 2026-12-10T11:30:00+06:00.");
        }

        return value;
    }

    public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WriteStringValue(DhakaTime.ToDhaka(value).ToString(OutputFormat, CultureInfo.InvariantCulture));
    }

    [GeneratedRegex(@"T\d{2}:\d{2}(:\d{2}(\.\d+)?)?(Z|[+-]\d{2}:\d{2})$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HasExplicitOffset();
}
