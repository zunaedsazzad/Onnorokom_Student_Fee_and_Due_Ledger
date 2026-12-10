using System.Net;
using FeeLedger.IntegrationTests.Fixtures;
using FeeLedger.IntegrationTests.Support;
using Microsoft.AspNetCore.Hosting;

namespace FeeLedger.IntegrationTests.Features;

/// <summary>
/// NFR-01, NFR-02, FR-PY-08, NFR-05: payments under simultaneous requests. Every request is in
/// flight at once against the real database, so the row locks and the receipt counter do the work.
/// </summary>
public class PaymentConcurrencyTests(ApiFactory factory) : PaymentTestBase(factory)
{
    [Fact]
    public async Task Fifty_simultaneous_payments_never_collect_more_than_the_payable()
    {
        var (branch, student) = await ScenarioAsync();
        const long amount = 450; // 34 × 450 = 15,300 exactly; 50 × 450 = 22,500

        var responses = await Task.WhenAll(Enumerable.Range(0, 50).Select(_ => PayAsync(student.Id, Body(branch, amount))));

        var created = responses.Count(r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(34, created);
        foreach (var refused in responses.Where(r => r.StatusCode != HttpStatusCode.Created))
        {
            await refused.ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "AMOUNT_EXCEEDS_DUE");
        }

        var ledger = await LedgerAsync(student.Id);
        Assert.Equal((Payable, 0L), (ledger.Student.PaidAmount, ledger.Student.Due));
        Assert.Equal(Payable, ledger.Payments.Sum(p => p.Amount));
        Assert.Equal(Enumerable.Range(1, 34).Select(i => (long)i), await SerialsAsync(branch));
        Assert.Equal(34, await CounterAsync(branch));
        // Each payment saw the balance left by the one before it.
        Assert.Equal(Enumerable.Range(0, 34).Select(i => Payable - (amount * (i + 1))).OrderDescending(),
            ledger.Payments.Select(p => p.DueAfter).OrderDescending());
    }

    [Fact]
    public async Task Receipts_stay_gap_free_when_failing_and_successful_payments_interleave()
    {
        var mirpur = await BranchAsync();
        var program = await ProgramAsync();
        var students = new[]
        {
            await StudentAsync(mirpur, program, "01712345671"),
            await StudentAsync(mirpur, program, "01712345672"),
            await StudentAsync(mirpur, program, "01712345673"),
        };

        // Per student: 20 × 1,000 against a due of 15,300 → 15 succeed, 5 are refused mid-stream.
        var requests = students.SelectMany(s => Enumerable.Range(0, 20).Select(_ => s))
            .OrderBy(_ => Random.Shared.Next())
            .Select(s => PayAsync(s.Id, Body(mirpur, 1000)));
        var responses = await Task.WhenAll(requests);

        Assert.Equal(45, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(15, responses.Count(r => r.StatusCode == HttpStatusCode.UnprocessableEntity));
        Assert.Equal(Enumerable.Range(1, 45).Select(i => (long)i), await SerialsAsync(mirpur));
        Assert.Equal(45, await CounterAsync(mirpur));
        foreach (var student in students)
        {
            Assert.Equal(15000, (await LedgerAsync(student.Id)).Student.PaidAmount);
        }
    }

    [Fact]
    public async Task The_same_key_sent_ten_times_at_once_creates_one_payment()
    {
        var (branch, student) = await ScenarioAsync();

        var responses = await Task.WhenAll(Enumerable.Range(0, 10)
            .Select(_ => PayAsync(student.Id, Body(branch, 5000), "double-click")));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(9, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        var bodies = await Task.WhenAll(responses.Select(BodyTextAsync));
        Assert.Single(bodies.Distinct(StringComparer.Ordinal));
        Assert.Equal((1L, 1L), (await PaymentCountAsync(), await CounterAsync(branch)));
        Assert.Equal(5000, (await LedgerAsync(student.Id)).Student.PaidAmount);
    }

    [Fact]
    public async Task The_same_key_racing_on_two_students_pays_only_one()
    {
        var branch = await BranchAsync();
        var program = await ProgramAsync();
        var first = await StudentAsync(branch, program, "01712345671");
        var second = await StudentAsync(branch, program, "01712345672");

        for (var round = 0; round < 5; round++)
        {
            var key = $"shared-{round}";
            var responses = await Task.WhenAll(
                PayAsync(first.Id, Body(branch, 100), key),
                PayAsync(second.Id, Body(branch, 100), key));

            Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
            await responses.Single(r => r.StatusCode != HttpStatusCode.Created)
                .ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "IDEMPOTENCY_KEY_REUSED");
        }

        Assert.Equal(5, await PaymentCountAsync());
        Assert.Equal(Enumerable.Range(1, 5).Select(i => (long)i), await SerialsAsync(branch));
    }

    [Fact]
    public async Task Payments_stay_correct_when_redis_is_down()
    {
        var (branch, student) = await ScenarioAsync();
        // Nothing listens on port 1; short timeouts keep each failed cache call quick.
        await using var redisDown = Factory.WithWebHostBuilder(builder => builder.UseSetting(
            "ConnectionStrings:Redis", "127.0.0.1:1,connectTimeout=200,asyncTimeout=200,syncTimeout=200,connectRetry=0"));
        using var client = redisDown.CreateClient();

        var first = await PayAsync(student.Id, Body(branch, 5000), "no-redis", client);
        var replay = await PayAsync(student.Id, Body(branch, 5000), "no-redis", client);
        var reused = await PayAsync(student.Id, Body(branch, 4000), "no-redis", client);
        var concurrent = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => PayAsync(student.Id, Body(branch, 2000), client: client)));

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Equal(await BodyTextAsync(first), await BodyTextAsync(replay));
        await reused.ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "IDEMPOTENCY_KEY_REUSED");
        Assert.Equal(5, concurrent.Count(r => r.StatusCode == HttpStatusCode.Created)); // 10,300 due → 5 × 2,000
        var ledger = await LedgerAsync(student.Id);
        Assert.Equal((Payable - 300, 300L), (ledger.Student.PaidAmount, ledger.Student.Due));
        Assert.Equal(Enumerable.Range(1, 6).Select(i => (long)i), await SerialsAsync(branch));
    }
}
