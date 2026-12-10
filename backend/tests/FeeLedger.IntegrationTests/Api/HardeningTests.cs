using System.Net;
using System.Text;
using FeeLedger.IntegrationTests.Fixtures;
using FeeLedger.IntegrationTests.Support;

namespace FeeLedger.IntegrationTests.Api;

/// <summary>Request size limit and defensive response headers.</summary>
public class HardeningTests(ApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task A_body_over_64_KB_is_refused_with_413_before_it_is_read()
    {
        var json = $$"""{"name": "{{new string('x', 70 * 1024)}}", "code": "001"}""";

        var response = await Client.PostAsync(new Uri("/branches", UriKind.Relative),
            new StringContent(json, Encoding.UTF8, "application/json"));

        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.RequestEntityTooLarge, "REQUEST_TOO_LARGE");
        Assert.Equal("The request is larger than the 64 KB limit.", problem.Detail);
    }

    [Fact]
    public async Task Responses_carry_defensive_headers()
    {
        var response = await Client.GetAsync(new Uri("/branches", UriKind.Relative));

        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("no-referrer", response.Headers.GetValues("Referrer-Policy").Single());
    }
}
