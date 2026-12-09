using FeeLedger.Application.Common.Errors;

namespace FeeLedger.Infrastructure.Persistence;

/// <summary>
/// Maps named database constraints to client-facing errors. Handlers pre-check for friendly
/// messages; these constraints are the race-safe backstop and must give the same answer.
/// Feature phases add an entry next to each unique/check constraint they create.
/// </summary>
internal static class ConstraintErrors
{
    private static readonly Dictionary<string, (string Code, string Message)> Map = new(StringComparer.Ordinal)
    {
    };

    public static bool TryGet(string? constraintName, out (string Code, string Message) error)
    {
        if (constraintName is not null && Map.TryGetValue(constraintName, out error))
        {
            return true;
        }

        error = default;
        return false;
    }
}
