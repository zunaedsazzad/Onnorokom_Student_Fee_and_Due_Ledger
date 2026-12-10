namespace FeeLedger.Api.Infrastructure;

/// <summary>
/// Caps request bodies and sets defensive response headers. The largest real body (a program with
/// all its courses) is a few kilobytes, so 64 KB is generous; a larger body is refused with 413
/// <c>REQUEST_TOO_LARGE</c> before it is read. A body without Content-Length (chunked) is cut off
/// by Kestrel's limit (set to the same value in Program.cs) and ends in the same 413.
/// </summary>
internal sealed class RequestHardeningMiddleware(RequestDelegate next)
{
    public const long MaxRequestBodyBytes = 64 * 1024;

    public Task InvokeAsync(HttpContext context)
    {
        if (context.Request.ContentLength > MaxRequestBodyBytes)
        {
            throw new BadHttpRequestException(
                $"Request body is larger than the {MaxRequestBodyBytes / 1024} KB limit.", StatusCodes.Status413PayloadTooLarge);
        }

        var headers = context.Response.Headers;
        headers.XContentTypeOptions = "nosniff";
        headers.XFrameOptions = "DENY";
        headers["Referrer-Policy"] = "no-referrer";
        return next(context);
    }
}
