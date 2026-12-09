namespace FeeLedger.Api.Infrastructure;

internal sealed class FrontendCorsOptions
{
    public const string SectionName = "Cors";
    public const string PolicyName = "frontend";

    /// <summary>Origins allowed to call the API (env: <c>Cors__AllowedOrigins__0</c>, ...).</summary>
    public string[] AllowedOrigins { get; init; } = [];
}
