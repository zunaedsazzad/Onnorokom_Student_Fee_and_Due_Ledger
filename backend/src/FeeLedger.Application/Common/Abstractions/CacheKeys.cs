namespace FeeLedger.Application.Common.Abstractions;

/// <summary>Central list of cache keys so writers know exactly what to invalidate.</summary>
public static class CacheKeys
{
    public const string Branches = "branches:all";
    public const string Programs = "programs:all";

    public static string Idempotency(string scope, string key) => $"idem:{scope}:{key}";
}
