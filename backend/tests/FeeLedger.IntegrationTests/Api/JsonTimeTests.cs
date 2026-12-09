using System.Net;
using System.Text.Json;
using FeeLedger.IntegrationTests.Fixtures;
using FeeLedger.IntegrationTests.Support;

namespace FeeLedger.IntegrationTests.Api;

/// <summary>Timestamps leave the API in Dhaka time and must arrive with an explicit offset (BR-09).</summary>
public class JsonTimeTests(ApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task Timestamps_are_written_in_Dhaka_offset()
    {
        var response = await Client.PostJsonAsync("/_probe/validation",
            new { amount = 1, discountPercent = 0, mobile = "01712345678", receivedAt = "2026-12-10T05:30:00Z" });

        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("2026-12-10T11:30:00+06:00", body.RootElement.GetProperty("receivedAt").GetString());
    }

    [Theory]
    [InlineData("2026-12-10T11:30:00")]
    [InlineData("2026-12-10")]
    [InlineData("10/12/2026 11:30")]
    public async Task Timestamps_without_offset_are_rejected_on_the_field(string value)
    {
        var response = await Client.PostJsonAsync("/_probe/validation",
            new { amount = 1, discountPercent = 0, mobile = "01712345678", receivedAt = value });

        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        Assert.Contains("offset", problem.Errors!["receivedAt"].Single(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Api_uses_the_injected_clock()
    {
        Factory.Clock.Set(new DateTimeOffset(2026, 12, 9, 18, 30, 0, TimeSpan.Zero));

        var clock = await (await Client.GetAsync(new Uri("/_probe/clock", UriKind.Relative)))
            .ShouldBeAsync<JsonElement>(HttpStatusCode.OK);

        Assert.Equal("2026-12-10T00:30:00+06:00", clock.GetProperty("now").GetString());
    }
}
