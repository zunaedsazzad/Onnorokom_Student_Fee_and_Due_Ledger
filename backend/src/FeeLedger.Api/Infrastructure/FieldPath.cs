namespace FeeLedger.Api.Infrastructure;

/// <summary>Builds the camelCase field keys used in problem+json <c>errors</c>.</summary>
internal static class FieldPath
{
    /// <summary><c>Courses[0].Fee</c> → <c>courses[0].fee</c>.</summary>
    public static string ToCamelCase(string propertyPath) =>
        string.IsNullOrEmpty(propertyPath)
            ? "body"
            : string.Join('.', propertyPath.Split('.').Select(LowerFirst));

    /// <summary><c>$.courses[0].fee</c> → <c>courses[0].fee</c>; the root (<c>$</c>) → <c>body</c>.</summary>
    public static string FromJsonPath(string? jsonPath)
    {
        if (string.IsNullOrEmpty(jsonPath) || jsonPath == "$")
        {
            return "body";
        }

        var path = jsonPath.StartsWith("$.", StringComparison.Ordinal) ? jsonPath[2..] : jsonPath.TrimStart('$');
        return ToCamelCase(path);
    }

    private static string LowerFirst(string segment) =>
        segment.Length == 0 ? segment : char.ToLowerInvariant(segment[0]) + segment[1..];
}
