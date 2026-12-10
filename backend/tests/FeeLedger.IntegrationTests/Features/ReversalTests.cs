using System.Net;
using System.Text;
using FeeLedger.IntegrationTests.Fixtures;
using FeeLedger.IntegrationTests.Support;

namespace FeeLedger.IntegrationTests.Features;

/// <summary>FR-RV-01..05, BR-11, FR-RC-04: reversing a payment once, with a reason.</summary>
public class ReversalTests(ApiFactory factory) : PaymentTestBase(factory)
{
    private sealed record ReversalDto(Guid Id, Guid PaymentId, Guid StudentId, string ReceiptNo, long Amount,
        string Reason, DateTimeOffset ReversedAt, Guid PaymentBranchId, Guid ReversingBranchId,
        string ReversingBranchName, long DueAfter);

    private sealed record ReverseResultDto(ReversalDto Reversal, long Due);

    private sealed record LedgerReversalDto(Guid Id, Guid PaymentId, string ReceiptNo, long Amount, string Reason,
        DateTimeOffset ReversedAt, Guid ReversingBranchId, string ReversingBranchName, long DueAfter);

    private sealed record FullLedgerDto(StudentDto Student, List<LedgerPaymentDto> Payments, List<LedgerReversalDto> Reversals);

    private sealed record ReceiptStatusDto(string ReceiptNo, string Status);

    private Task<HttpResponseMessage> ReverseAsync(Guid paymentId, object body, string? key = null) =>
        Client.PostJsonAsync($"/payments/{paymentId}/reversal", body, key ?? Guid.NewGuid().ToString());

    private static object Why(BranchDto branch, string reason = "Wrong student selected") =>
        new { reason, branchId = branch.Id };

    private async Task<FullLedgerDto> FullLedgerAsync(Guid studentId) =>
        await (await Client.GetAsync(new Uri($"/students/{studentId}", UriKind.Relative)))
            .ShouldBeAsync<FullLedgerDto>(HttpStatusCode.OK);

    private Task<string> PaymentRowAsync(Guid paymentId) =>
        ScalarAsync<string>($"SELECT row_to_json(p)::text FROM payments p WHERE id = '{paymentId}'");

    [Fact]
    public async Task A_reversal_raises_the_due_and_records_reason_time_and_branch()
    {
        var mirpur = await BranchAsync();
        var uttara = await BranchAsync("Uttara", "002");
        var student = await StudentAsync(mirpur, await ProgramAsync());
        var paid = await PayOkAsync(student.Id, Body(mirpur, 5000));
        Factory.Clock.Advance(TimeSpan.FromHours(2));

        var response = await ReverseAsync(paid.Payment.Id, Why(uttara, "  Wrong student selected  "));

        var result = await response.ShouldBeAsync<ReverseResultDto>(HttpStatusCode.Created);
        Assert.Equal($"/payments/{paid.Payment.Id}", response.Headers.Location?.OriginalString);
        Assert.Equal(Payable, result.Due);
        Assert.Equal(new ReversalDto(result.Reversal.Id, paid.Payment.Id, student.Id, "0010000001", 5000,
            "Wrong student selected", ApiFactory.DefaultNow.AddHours(2), mirpur.Id, uttara.Id, "Uttara", Payable),
            result.Reversal);

        var ledger = await FullLedgerAsync(student.Id);
        Assert.Equal((0L, Payable), (ledger.Student.PaidAmount, ledger.Student.Due));
        Assert.Equal("Reversed", ledger.Payments.Single().Status);
        var listed = ledger.Reversals.Single();
        Assert.Equal(("0010000001", "Wrong student selected", "Uttara", 5000L),
            (listed.ReceiptNo, listed.Reason, listed.ReversingBranchName, listed.Amount));

        var receipt = await (await Client.GetAsync(new Uri($"/payments/{paid.Payment.Id}", UriKind.Relative)))
            .ShouldBeAsync<ReceiptStatusDto>(HttpStatusCode.OK);
        Assert.Equal(("0010000001", "Reversed"), (receipt.ReceiptNo, receipt.Status));
    }

    [Fact]
    public async Task The_payment_row_is_byte_identical_after_the_reversal()
    {
        var (branch, student) = await ScenarioAsync();
        var paid = await PayOkAsync(student.Id, Body(branch, 5000));
        var before = await PaymentRowAsync(paid.Payment.Id);

        await (await ReverseAsync(paid.Payment.Id, Why(branch))).ShouldBeAsync<ReverseResultDto>(HttpStatusCode.Created);

        Assert.Equal(before, await PaymentRowAsync(paid.Payment.Id));
    }

    [Fact]
    public async Task A_second_reversal_returns_409()
    {
        var (branch, student) = await ScenarioAsync();
        var paid = await PayOkAsync(student.Id, Body(branch, 5000));
        await (await ReverseAsync(paid.Payment.Id, Why(branch))).ShouldBeAsync<ReverseResultDto>(HttpStatusCode.Created);

        var problem = await (await ReverseAsync(paid.Payment.Id, Why(branch, "Trying again")))
            .ShouldBeProblemAsync(HttpStatusCode.Conflict, "PAYMENT_ALREADY_REVERSED");

        Assert.Equal("Receipt 0010000001 was already reversed. A payment can be reversed only once.", problem.Detail);
        Assert.Equal(1, await ScalarAsync<long>("SELECT count(*) FROM reversals"));
        Assert.Equal(0, (await FullLedgerAsync(student.Id)).Student.PaidAmount);
    }

    [Fact]
    public async Task Resending_the_key_replays_with_200_not_409_and_a_changed_reason_is_refused()
    {
        var (branch, student) = await ScenarioAsync();
        var paid = await PayOkAsync(student.Id, Body(branch, 5000));
        var first = await ReverseAsync(paid.Payment.Id, Why(branch), "undo-1");
        var original = await BodyTextAsync(first);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var fromCache = await ReverseAsync(paid.Payment.Id, Why(branch), "undo-1");
        await FlushRedisAsync();
        var fromDatabase = await ReverseAsync(paid.Payment.Id, Why(branch), "undo-1");

        foreach (var replay in new[] { fromCache, fromDatabase })
        {
            Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
            Assert.Equal(original, await BodyTextAsync(replay));
            Assert.Equal("true", replay.Headers.GetValues("Idempotent-Replayed").Single());
        }

        await (await ReverseAsync(paid.Payment.Id, Why(branch, "A different reason"), "undo-1"))
            .ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "IDEMPOTENCY_KEY_REUSED");
        Assert.Equal(1, await ScalarAsync<long>("SELECT count(*) FROM reversals"));
    }

    [Fact]
    public async Task Ten_simultaneous_reversals_reverse_once()
    {
        var (branch, student) = await ScenarioAsync();
        var paid = await PayOkAsync(student.Id, Body(branch, 5000));

        var responses = await Task.WhenAll(Enumerable.Range(0, 10)
            .Select(i => ReverseAsync(paid.Payment.Id, Why(branch, $"Duplicate entry {i}"))));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        foreach (var refused in responses.Where(r => r.StatusCode != HttpStatusCode.Created))
        {
            await refused.ShouldBeProblemAsync(HttpStatusCode.Conflict, "PAYMENT_ALREADY_REVERSED");
        }

        var ledger = await FullLedgerAsync(student.Id);
        Assert.Equal((0L, Payable), (ledger.Student.PaidAmount, ledger.Student.Due));
        Assert.Single(ledger.Reversals);
    }

    [Fact]
    public async Task Payments_and_reversals_at_the_same_moment_keep_the_balance_exact()
    {
        var (branch, student) = await ScenarioAsync();
        var payments = new List<RecordPaymentDto>();
        for (var i = 0; i < 5; i++)
        {
            payments.Add(await PayOkAsync(student.Id, Body(branch, 1000)));
        }

        // 5 reversals and 15 more payments of 1,000 race; the balance must add up whatever the order.
        var reversals = payments.Select(p => ReverseAsync(p.Payment.Id, Why(branch)));
        var morePayments = Enumerable.Range(0, 15).Select(_ => PayAsync(student.Id, Body(branch, 1000)));
        var responses = await Task.WhenAll(reversals.Concat(morePayments));

        Assert.All(responses.Take(5), r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
        var ledger = await FullLedgerAsync(student.Id);
        var activePaid = ledger.Payments.Where(p => p.Status == "Active").Sum(p => p.Amount);
        Assert.Equal(activePaid, ledger.Student.PaidAmount); // BR-07: due = payable − active payments
        Assert.Equal(Payable - activePaid, ledger.Student.Due);
        Assert.InRange(ledger.Student.PaidAmount, 0, Payable);
    }

    [Fact]
    public async Task A_reversed_receipt_number_is_never_issued_again()
    {
        var (branch, student) = await ScenarioAsync();
        var paid = await PayOkAsync(student.Id, Body(branch, 5000));
        await (await ReverseAsync(paid.Payment.Id, Why(branch))).ShouldBeAsync<ReverseResultDto>(HttpStatusCode.Created);

        var next = await PayOkAsync(student.Id, Body(branch, Payable));

        Assert.Equal("0010000002", next.ReceiptNo);
        Assert.Equal(0, next.Due);
        Assert.Equal(2, await CounterAsync(branch));
    }

    [Theory]
    [InlineData("""{"reason": "oops"}""", "reason", "Give a reason of at least 5 characters.")]
    [InlineData("""{"reason": "     "}""", "reason", "Give a reason of at least 5 characters.")]
    [InlineData("""{}""", "reason", "Give a reason of at least 5 characters.")]
    public async Task A_short_or_missing_reason_is_a_field_error(string json, string field, string message)
    {
        var (branch, student) = await ScenarioAsync();
        var paid = await PayOkAsync(student.Id, Body(branch, 5000));
        var body = json.Replace("}", $"{(json == "{}" ? "" : ",")} \"branchId\": \"{branch.Id}\"}}", StringComparison.Ordinal);

        var problem = await (await SendRawAsync(paid.Payment.Id, body, Guid.NewGuid().ToString()))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");

        Assert.Equal([message], problem.Errors![field]);
        Assert.Equal(0, await ScalarAsync<long>("SELECT count(*) FROM reversals"));
    }

    [Fact]
    public async Task Missing_key_branch_or_unknown_ids_are_refused()
    {
        var (branch, student) = await ScenarioAsync();
        var paid = await PayOkAsync(student.Id, Body(branch, 5000));

        await (await SendRawAsync(paid.Payment.Id, $$"""{"reason": "Wrong student", "branchId": "{{branch.Id}}"}""", null))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "IDEMPOTENCY_KEY_REQUIRED");
        var noBranch = await (await SendRawAsync(paid.Payment.Id, """{"reason": "Wrong student"}""", Guid.NewGuid().ToString()))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        Assert.Equal(["Choose a branch first."], noBranch.Errors!["branchId"]);
        await (await ReverseAsync(Guid.NewGuid(), Why(branch)))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "PAYMENT_NOT_FOUND");
        await (await ReverseAsync(paid.Payment.Id, new { reason = "Wrong student", branchId = Guid.NewGuid() }))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "BRANCH_NOT_FOUND");

        Assert.Equal(5000, (await FullLedgerAsync(student.Id)).Student.PaidAmount);
    }

    [Theory]
    [InlineData("PUT")]
    [InlineData("PATCH")]
    [InlineData("DELETE")]
    public async Task Reversals_cannot_be_edited_or_deleted(string method)
    {
        var (branch, student) = await ScenarioAsync();
        var paid = await PayOkAsync(student.Id, Body(branch, 5000));

        var response = await Client.SendAsync(new HttpRequestMessage(new HttpMethod(method),
            new Uri($"/payments/{paid.Payment.Id}/reversal", UriKind.Relative)));

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
    }

    private Task<HttpResponseMessage> SendRawAsync(Guid paymentId, string json, string? key)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, new Uri($"/payments/{paymentId}/reversal", UriKind.Relative))
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };
        if (key is not null)
        {
            request.Headers.TryAddWithoutValidation("Idempotency-Key", key);
        }

        return Client.SendAsync(request);
    }
}
