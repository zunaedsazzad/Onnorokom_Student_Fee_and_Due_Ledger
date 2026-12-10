using System.Globalization;
using System.Net;
using FeeLedger.Application.Features.Demo;
using FeeLedger.IntegrationTests.Fixtures;
using FeeLedger.IntegrationTests.Support;
using Microsoft.Extensions.DependencyInjection;

namespace FeeLedger.IntegrationTests.Features;

/// <summary>FR-CF-05: two weeks of demo history, made through the real handlers, so every rule holds.</summary>
public class DemoSeedTests(ApiFactory factory) : PaymentTestBase(factory)
{
    private sealed record SummaryDto(int PaymentCount, long GrossCollected, int ReversalCount, long TotalReversed, long NetCash);

    private sealed record ReportDto(SummaryDto Summary);

    private async Task<DemoSeedResult?> SeedAsync()
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<DemoSeeder>().SeedIfEmptyAsync(CancellationToken.None);
    }

    [Fact]
    public async Task An_empty_database_gets_two_weeks_of_consistent_history()
    {
        var result = await SeedAsync();

        Assert.NotNull(result);
        Assert.Equal((8, 5, 3), (result.Branches, result.Programs, result.FeeChanges));
        Assert.Equal(result.Students, await ScalarAsync<long>("SELECT count(*) FROM students"));
        Assert.Equal(result.Payments, await ScalarAsync<long>("SELECT count(*) FROM payments"));
        Assert.Equal(result.Reversals, await ScalarAsync<long>("SELECT count(*) FROM reversals"));
        Assert.Equal(3, await ScalarAsync<long>("SELECT count(*) FROM course_fee_changes"));
        Assert.InRange(result.Students, 90, 100); // a few admissions planned for later today do not happen yet
        Assert.InRange(result.Payments, 120, 300);
        Assert.InRange(result.Reversals, 2, 20);
        Assert.InRange(result.BackdatedPayments, 1, 40);

        // Receipt series are gap-free per branch; nothing is dated after "now".
        Assert.Equal(0, await ScalarAsync<long>("""
            SELECT count(*) FROM branches b LEFT JOIN branch_receipt_counters c ON c.branch_id = b.id
            WHERE coalesce(c.last_serial, 0) <> (SELECT count(*) FROM payments p WHERE p.branch_id = b.id)
            """));
        Assert.Equal(0, await ScalarAsync<long>(
            $"SELECT count(*) FROM payments WHERE recorded_at > '{ApiFactory.DefaultNow:O}' OR received_at > recorded_at"));

        // The cases the demo is meant to show are all there.
        Assert.True(await ScalarAsync<long>("SELECT count(*) FROM students WHERE total_payable = 0") >= 1, "scholarship");
        Assert.True(await ScalarAsync<long>("SELECT count(*) FROM students WHERE paid_amount = 0 AND total_payable > 0") >= 1, "unpaid");
        Assert.True(await ScalarAsync<long>("SELECT count(*) FROM students WHERE due = 0 AND paid_amount > 0") >= 1, "fully paid");
        Assert.True(await ScalarAsync<long>("SELECT count(*) FROM students WHERE due > 0 AND paid_amount > 0") >= 1, "partly paid");
        Assert.True(await ScalarAsync<long>(
            "SELECT count(*) FROM payments p JOIN students s ON s.id = p.student_id WHERE p.branch_id <> s.admission_branch_id") >= 1,
            "paid at another branch");
        Assert.True(await ScalarAsync<long>(
            "SELECT count(*) FROM (SELECT program_id, mobile FROM students GROUP BY 1, 2 HAVING count(*) > 1) d") >= 1,
            "siblings sharing a mobile");
        Assert.True(await ScalarAsync<long>(
            "SELECT count(DISTINCT discount_percent) FROM students") >= 6, "mixed discounts");
        Assert.True(await ScalarAsync<long>(
            "SELECT count(DISTINCT (recorded_at AT TIME ZONE 'Asia/Dhaka')::date) FROM payments") >= 10, "payments on most days");

        // The collection reports of every branch over the fortnight add up to what students have paid.
        var branches = await (await Client.GetAsync(new Uri("/branches", UriKind.Relative)))
            .ShouldBeAsync<List<BranchDto>>(HttpStatusCode.OK);
        var today = DateOnly.FromDateTime(ApiFactory.DefaultNow.ToOffset(TimeSpan.FromHours(6)).DateTime);
        long net = 0;
        int payments = 0, reversals = 0;
        foreach (var branch in branches)
        {
            for (var day = today.AddDays(-(DemoSeeder.Days - 1)); day <= today; day = day.AddDays(1))
            {
                var date = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                var report = await (await Client.GetAsync(new Uri($"/branches/{branch.Id}/collections?date={date}", UriKind.Relative)))
                    .ShouldBeAsync<ReportDto>(HttpStatusCode.OK);
                (payments, reversals, net) = (payments + report.Summary.PaymentCount,
                    reversals + report.Summary.ReversalCount, net + report.Summary.NetCash);
            }
        }

        Assert.Equal((result.Payments, result.Reversals), (payments, reversals));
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
