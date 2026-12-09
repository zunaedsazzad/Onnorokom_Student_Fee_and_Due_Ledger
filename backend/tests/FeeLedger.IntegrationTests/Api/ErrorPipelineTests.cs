using System.Net;
using FeeLedger.IntegrationTests.Fixtures;
using FeeLedger.IntegrationTests.Support;

namespace FeeLedger.IntegrationTests.Api;

/// <summary>Shared problem+json behaviour every feature relies on (FR-UI-04, NFR-09).</summary>
public class ErrorPipelineTests(ApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task Validation_errors_are_reported_per_field_in_camel_case()
    {
        var response = await Client.PostJsonAsync("/_probe/validation",
            new { amount = 1500.50m, discountPercent = 12.345m, mobile = "12345" });

        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        Assert.NotNull(problem.Errors);
        Assert.Contains("whole number of taka", problem.Errors["amount"].Single(), StringComparison.Ordinal);
        Assert.Contains("2 decimal places", problem.Errors["discountPercent"].Single(), StringComparison.Ordinal);
        Assert.Contains("Bangladeshi mobile", problem.Errors["mobile"].Single(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Valid_request_reaches_the_handler()
    {
        var response = await Client.PostJsonAsync("/_probe/validation",
            new { amount = 1500, discountPercent = 33.33m, mobile = "+880 1712-345678" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Wrong_json_type_is_a_field_error()
    {
        var response = await Client.PostRawJsonAsync("/_probe/validation",
            """{ "amount": "lots", "discountPercent": 0, "mobile": "01712345678" }""");

        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        Assert.True(problem.Errors!.ContainsKey("amount"));
    }

    [Fact]
    public async Task Malformed_json_is_a_bad_request()
    {
        var response = await Client.PostRawJsonAsync("/_probe/validation", """{ "amount": 15""");

        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "BAD_REQUEST");
        Assert.Equal("The request body is not valid JSON.", problem.Detail);
    }

    [Fact]
    public async Task Missing_body_is_a_bad_request()
    {
        var response = await Client.PostRawJsonAsync("/_probe/validation", "");

        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "BAD_REQUEST");
    }

    [Fact]
    public async Task Query_binding_failure_is_a_bad_request()
    {
        var response = await Client.GetAsync(new Uri("/_probe/paging?page=abc", UriKind.Relative));

        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "BAD_REQUEST");
    }

    [Fact]
    public async Task App_exceptions_keep_their_code_and_message()
    {
        var response = await Client.GetAsync(new Uri("/_probe/conflict", UriKind.Relative));

        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "PROBE_TAKEN");
        Assert.Equal("Probe already exists.", problem.Detail);
    }

    [Fact]
    public async Task Unexpected_errors_hide_internals_and_carry_the_correlation_id()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/_probe/crash", UriKind.Relative));
        request.Headers.Add("X-Correlation-Id", "corr-500");

        var response = await Client.SendAsync(request);

        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.InternalServerError, "INTERNAL_ERROR");
        Assert.DoesNotContain("secret", problem.Detail, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("corr-500", problem.TraceId);
    }

    [Fact]
    public async Task Database_unique_violation_becomes_409()
    {
        var value = Random.Shared.Next();
        var first = await Client.PostAsync(new Uri($"/_probe/unique?value={value}", UriKind.Relative), null);
        var second = await Client.PostAsync(new Uri($"/_probe/unique?value={value}", UriKind.Relative), null);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        await second.ShouldBeProblemAsync(HttpStatusCode.Conflict, "CONFLICT");
    }

    [Fact]
    public async Task Unknown_route_returns_problem_json()
    {
        var response = await Client.GetAsync(new Uri("/does-not-exist", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }
}
