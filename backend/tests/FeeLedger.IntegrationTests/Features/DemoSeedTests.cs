using System.Net;
using System.Text.Json;
using FeeLedger.Application.Features.Demo;
using FeeLedger.IntegrationTests.Fixtures;
using FeeLedger.IntegrationTests.Support;
using Microsoft.Extensions.DependencyInjection;

namespace FeeLedger.IntegrationTests.Features;

/// <summary>FR-CF-05: demo data goes through the real handlers, so every rule holds for it.</summary>
public class DemoSeedTests(ApiFactory factory) : PaymentTestBase(factory)
{
    private sealed record SummaryDto(int PaymentCount, long GrossCollected, int ReversalCount, long TotalReversed, long NetCash);

    private sealed record ReportDto(SummaryDto Summary);

    private sealed record PageDto(List<JsonElement> Items, long TotalItems);

    private async Task<DemoSeedResult?> SeedAsync()
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<DemoSeeder>().SeedIfEmptyAsync(CancellationToken.None);
    }

    [Fact]
    public async Task An_empty_database_gets_branches_programs_students_payments_and_reversals()
    {
        var result = await SeedAsync();

        Assert.Equal(new DemoSeedResult(3, 2, 20, 21, 2), result);
        var branches = await (await Client.GetAsync(new Uri("/branches", UriKind.Relative)))
            .ShouldBeAsync<List<BranchDto>>(HttpStatusCode.OK);
        Assert.Equal(["001 Farmgate", "002 Mirpur", "003 Chattogram GEC"],
            branches.OrderBy(b => b.Code).Select(b => $"{b.Code} {b.Name}"));
        var students = await (await Client.GetAsync(new Uri("/students?size=100", UriKind.Relative)))
            .ShouldBeAsync<PageDto>(HttpStatusCode.OK);
        Assert.Equal(20, students.TotalItems);

        // Yesterday's and today's reports across all branches account for every payment and reversal.
        long net = 0;
        int payments = 0, reversals = 0;
        foreach (var branch in branches)
        {
            foreach (var date in new[] { "2026-12-09", "2026-12-10" })
            {
                var report = await (await Client.GetAsync(new Uri($"/branches/{branch.Id}/collections?date={date}", UriKind.Relative)))
                    .ShouldBeAsync<ReportDto>(HttpStatusCode.OK);
                (payments, reversals, net) = (payments + report.Summary.PaymentCount,
                    reversals + report.Summary.ReversalCount, net + report.Summary.NetCash);
            }
        }

        Assert.Equal((21, 2), (payments, reversals));
        Assert.Equal(await ScalarAsync<long>("SELECT sum(paid_amount)::bigint FROM students"), net);
    }

    [Fact]
    public async Task It_never_runs_twice_or_over_existing_data()
    {
        await BranchAsync();

        Assert.Null(await SeedAsync());
        Assert.Equal(1, await ScalarAsync<long>("SELECT count(*) FROM branches"));
    }
}
