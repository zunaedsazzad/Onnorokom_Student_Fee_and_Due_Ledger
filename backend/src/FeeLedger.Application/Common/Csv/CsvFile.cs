using System.Globalization;
using System.Text;
using FeeLedger.Application.Common.Errors;
using FeeLedger.Domain.Time;

namespace FeeLedger.Application.Common.Csv;

/// <summary>
/// CSV for Excel (FR-CL-07, EX-12): UTF-8 with a BOM so Bangla names open correctly, CRLF line
/// ends, RFC 4180 quoting, Dhaka local times, and text that Excel would run as a formula made safe.
/// </summary>
public sealed class CsvFile
{
    public const string ContentType = "text/csv; charset=utf-8";

    private static readonly UTF8Encoding Utf8WithBom = new(encoderShouldEmitUTF8Identifier: true);

    private readonly StringBuilder text = new();

    public CsvFile Line(params string[] fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        text.AppendJoin(',', fields.Select(Escape)).Append("\r\n");
        return this;
    }

    public CsvFile Blank()
    {
        text.Append("\r\n");
        return this;
    }

    public override string ToString() => text.ToString();

    /// <summary>The file's bytes, starting with the UTF-8 BOM.</summary>
    public byte[] ToBytes() => [.. Utf8WithBom.GetPreamble(), .. Utf8WithBom.GetBytes(text.ToString())];

    public static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);

    public static string Time(DateTimeOffset instant) =>
        DhakaTime.ToDhaka(instant).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

    public static string Date(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary><c>format</c> query value: true for <c>csv</c>, false for none/<c>json</c>, 400 otherwise.</summary>
    public static bool IsRequested(string? format) => format switch
    {
        null or "" or "json" => false,
        "csv" => true,
        _ => throw new BadRequestException("Format must be json or csv.", ErrorCodes.ValidationFailed,
            new Dictionary<string, string[]>(StringComparer.Ordinal) { ["format"] = ["Format must be json or csv."] }),
    };

    /// <summary>
    /// RFC 4180 quoting, plus a leading apostrophe on text that Excel would run as a formula
    /// (<c>=</c>, <c>+</c>, <c>-</c>, <c>@</c>): a name or reason typed by staff must stay text.
    /// Whole numbers, including negative reversal amounts, pass through as numbers.
    /// </summary>
    private static string Escape(string field)
    {
        var isNumber = long.TryParse(field, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _);
        if (!isNumber && field.Length > 0 && field[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
        {
            field = "'" + field;
        }

        return field.IndexOfAny([',', '"', '\r', '\n']) >= 0
            ? "\"" + field.Replace("\"", "\"\"", StringComparison.Ordinal) + "\""
            : field;
    }
}
