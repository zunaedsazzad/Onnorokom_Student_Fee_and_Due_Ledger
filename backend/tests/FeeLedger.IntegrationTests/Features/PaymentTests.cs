using System.Net;
using System.Text.Json;
using FeeLedger.IntegrationTests.Fixtures;
using FeeLedger.IntegrationTests.Support;

namespace FeeLedger.IntegrationTests.Features;

/// <summary>FR-PY-01..08, FR-RC-01..05, BR-07/08/10/12/14: the payment contract, one request at a time.</summary>
public class PaymentTests(ApiFactory factory) : PaymentTestBase(factory)
{
    private static readonly TimeSpan Dhaka = TimeSpan.FromHours(6);

    private sealed record ReceiptDto(Guid PaymentId, string ReceiptNo, long Amount, DateTimeOffset ReceivedAt,
        DateTimeOffset RecordedAt, long DueAfter, string Status, Guid StudentId, string StudentName,
        string RegistrationNo, string ProgramName, Guid BranchId, string BranchName, string BranchCode);

    [Fact]
    public async Task A_payment_returns_its_receipt_and_the_updated_due()
    {
        var (branch, student) = await ScenarioAsync();

        var response = await PayAsync(student.Id, Body(branch, 5000));

        var result = await response.ShouldBeAsync<RecordPaymentDto>(HttpStatusCode.Created);
        Assert.Equal($"/payments/{result.Payment.Id}", response.Headers.Location?.OriginalString);
        Assert.Equal(("0010000001", 10300L), (result.ReceiptNo, result.Due));
        Assert.Equal(("0010000001", 5000L, 10300L, "Mirpur"),
            (result.Payment.ReceiptNo, result.Payment.Amount, result.Payment.DueAfter, result.Payment.BranchName));
        Assert.Equal(ApiFactory.DefaultNow, result.Payment.ReceivedAt); // FR-PY-04: defaults to server time
        Assert.Equal(ApiFactory.DefaultNow, result.Payment.RecordedAt);

        var second = await PayOkAsync(student.Id, Body(branch, 3000));
        Assert.Equal(("0010000002", 7300L), (second.ReceiptNo, second.Due)); // BR-07 example

        var ledger = await LedgerAsync(student.Id);
        Assert.Equal((8000L, 7300L), (ledger.Student.PaidAmount, ledger.Student.Due));
        Assert.Equal(["0010000002", "0010000001"], ledger.Payments.Select(p => p.ReceiptNo));
        Assert.All(ledger.Payments, p => Assert.Equal("Active", p.Status));
        Assert.Equal([7300L, 10300L], ledger.Payments.Select(p => p.DueAfter));
    }

    [Fact]
    public async Task A_payment_at_another_branch_belongs_to_that_branch_and_its_receipt_series()
    {
        var mirpur = await BranchAsync();
        var uttara = await BranchAsync("Uttara", "002");
        var student = await StudentAsync(mirpur, await ProgramAsync());

        var atUttara = await PayOkAsync(student.Id, Body(uttara, 1000));
        var atMirpur = await PayOkAsync(student.Id, Body(mirpur, 1000));

        Assert.Equal(("0020000001", "Uttara"), (atUttara.ReceiptNo, atUttara.Payment.BranchName));
        Assert.Equal(uttara.Id, atUttara.Payment.BranchId);
        Assert.Equal("0010000001", atMirpur.ReceiptNo);
        Assert.Equal((1L, 1L), (await CounterAsync(mirpur), await CounterAsync(uttara)));
        Assert.Equal(mirpur.Id, (await LedgerAsync(student.Id)).Student.AdmissionBranchId);
    }

    [Fact]
    public async Task An_amount_above_the_due_returns_422_stating_the_due_and_uses_no_receipt_number()
    {
        var (branch, student) = await ScenarioAsync();
        await PayOkAsync(student.Id, Body(branch, 5000));
        await PayOkAsync(student.Id, Body(branch, 3000));

        var problem = await (await PayAsync(student.Id, Body(branch, 8000)))
            .ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "AMOUNT_EXCEEDS_DUE");

        Assert.Equal("Amount 8000 is more than the current due of 7300.", problem.Detail);
        Assert.Contains("7300", problem.Errors!["amount"].Single(), StringComparison.Ordinal);
        Assert.Equal((2L, 2L), (await PaymentCountAsync(), await CounterAsync(branch)));

        // The next good payment takes serial 3: the refused one left no gap (FR-RC-03).
        Assert.Equal("0010000003", (await PayOkAsync(student.Id, Body(branch, 7300))).ReceiptNo);
        Assert.Equal(0, (await LedgerAsync(student.Id)).Student.Due);
    }

    [Fact]
    public async Task A_student_with_nothing_due_cannot_pay()
    {
        var (branch, student) = await ScenarioAsync();
        await PayOkAsync(student.Id, Body(branch, Payable));

        var problem = await (await PayAsync(student.Id, Body(branch, 1)))
            .ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "AMOUNT_EXCEEDS_DUE");

        Assert.Equal("Amount 1 is more than the current due of 0.", problem.Detail);
    }

    [Theory]
    [InlineData("1500.50", "Amount must be a whole number of taka.")]
    [InlineData("0", "Amount must be more than 0.")]
    [InlineData("-100", "Amount must be more than 0.")]
    [InlineData("null", "Amount is required.")]
    [InlineData("\"abc\"", "This value is not valid.")]
    public async Task Invalid_amounts_return_400_on_the_amount_field(string amountJson, string message)
    {
        var (branch, student) = await ScenarioAsync();

        var problem = await (await PayRawAsync(student.Id,
                $$"""{"amount": {{amountJson}}, "branchId": "{{branch.Id}}"}""", Guid.NewGuid().ToString()))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");

        Assert.Equal([message], problem.Errors!["amount"]);
        Assert.Equal(0, await PaymentCountAsync());
    }

    [Fact]
    public async Task A_missing_branch_is_a_field_error_and_unknown_ids_are_404()
    {
        var (branch, student) = await ScenarioAsync();

        var missing = await (await PayRawAsync(student.Id, """{"amount": 100}""", Guid.NewGuid().ToString()))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        Assert.Equal(["Choose a branch first."], missing.Errors!["branchId"]);

        await (await PayAsync(student.Id, new { amount = 100, branchId = Guid.NewGuid() }))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "BRANCH_NOT_FOUND");
        await (await PayAsync(Guid.NewGuid(), Body(branch, 100)))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "STUDENT_NOT_FOUND");
        Assert.Equal(0, await CounterAsync(branch));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("has space")]
    [InlineData("0123456789012345678901234567890123456789012345678901234567890123x")]
    public async Task A_missing_or_unusable_idempotency_key_returns_400(string? key)
    {
        var (branch, student) = await ScenarioAsync();

        var problem = await (await PayRawAsync(student.Id,
                $$"""{"amount": 100, "branchId": "{{branch.Id}}"}""", key))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "IDEMPOTENCY_KEY_REQUIRED");

        Assert.Contains("Idempotency-Key", problem.Detail, StringComparison.Ordinal);
        Assert.Equal(0, await PaymentCountAsync());
    }

    [Fact]
    public async Task A_received_time_in_the_future_returns_400_but_now_is_fine()
    {
        var (branch, student) = await ScenarioAsync();

        var problem = await (await PayAsync(student.Id, Body(branch, 100, ApiFactory.DefaultNow.AddMinutes(1))))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "RECEIVED_AT_IN_FUTURE");
        Assert.Equal(["Received time cannot be in the future."], problem.Errors!["receivedAt"]);
        Assert.Contains("10 Dec 2026, 12:00", problem.Detail, StringComparison.Ordinal);

        var now = await PayOkAsync(student.Id, Body(branch, 100, ApiFactory.DefaultNow.ToOffset(Dhaka)));
        Assert.Equal(ApiFactory.DefaultNow, now.Payment.ReceivedAt);
    }

    [Fact]
    public async Task Backdating_allows_yesterday_from_midnight_dhaka_but_not_the_day_before()
    {
        var (branch, student) = await ScenarioAsync();
        // 10 Dec 00:30 in Dhaka is still 9 Dec in UTC: "yesterday" must be 9 Dec Dhaka, not 8 Dec.
        Factory.Clock.Set(new DateTimeOffset(2026, 12, 10, 0, 30, 0, Dhaka));

        var yesterdayMidnight = new DateTimeOffset(2026, 12, 9, 0, 0, 0, Dhaka);
        var allowed = await PayOkAsync(student.Id, Body(branch, 100, yesterdayMidnight));
        Assert.Equal(yesterdayMidnight, allowed.Payment.ReceivedAt);

        var problem = await (await PayAsync(student.Id, Body(branch, 100, yesterdayMidnight.AddSeconds(-1))))
            .ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "RECEIVED_AT_TOO_OLD");
        Assert.Equal(["Received time can only be today or yesterday."], problem.Errors!["receivedAt"]);
        Assert.Contains("09 Dec 2026", problem.Detail, StringComparison.Ordinal);
        Assert.Equal(1, await CounterAsync(branch));
    }

    [Fact]
    public async Task A_received_time_without_an_offset_is_refused()
    {
        var (branch, student) = await ScenarioAsync();

        var problem = await (await PayRawAsync(student.Id,
                $$"""{"amount": 100, "receivedAt": "2026-12-10T11:30:00", "branchId": "{{branch.Id}}"}""",
                Guid.NewGuid().ToString()))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");

        Assert.Contains("offset", problem.Errors!["receivedAt"].Single(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Resending_a_key_returns_the_original_response_with_200_and_no_second_payment()
    {
        var (branch, student) = await ScenarioAsync();
        var at = new DateTimeOffset(2026, 12, 10, 11, 0, 0, Dhaka);
        var first = await PayAsync(student.Id, Body(branch, 5000, at), "retry-1");
        var original = await BodyTextAsync(first);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Factory.Clock.Advance(TimeSpan.FromMinutes(5));

        var fromCache = await PayAsync(student.Id, Body(branch, 5000, at), "retry-1");
        await FlushRedisAsync();
        // The same instant written in UTC is the same request.
        var fromDatabase = await PayAsync(student.Id, Body(branch, 5000, at.ToUniversalTime()), "retry-1");

        foreach (var replay in new[] { fromCache, fromDatabase })
        {
            Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
            Assert.Equal(original, await BodyTextAsync(replay));
            Assert.Equal("true", replay.Headers.GetValues("Idempotent-Replayed").Single());
        }

        Assert.False(first.Headers.Contains("Idempotent-Replayed"));
        Assert.Equal((1L, 1L), (await PaymentCountAsync(), await CounterAsync(branch)));
        Assert.Equal(5000, (await LedgerAsync(student.Id)).Student.PaidAmount);
    }

    [Fact]
    public async Task Reusing_a_key_for_a_different_payment_returns_422()
    {
        var (branch, student) = await ScenarioAsync();
        var other = await StudentAsync(branch, await ProgramAsync("SSC 2027"), "01812345678");
        await PayOkAsync(student.Id, Body(branch, 5000), "key-1");

        await (await PayAsync(student.Id, Body(branch, 4000), "key-1"))
            .ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "IDEMPOTENCY_KEY_REUSED");
        await FlushRedisAsync();
        await (await PayAsync(student.Id, Body(branch, 4000), "key-1"))
            .ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "IDEMPOTENCY_KEY_REUSED");
        await (await PayAsync(other.Id, Body(branch, 5000), "key-1"))
            .ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "IDEMPOTENCY_KEY_REUSED");

        Assert.Equal(1, await PaymentCountAsync());
    }

    [Fact]
    public async Task A_replay_days_later_returns_what_happened_even_though_backdating_would_now_refuse_it()
    {
        var (branch, student) = await ScenarioAsync();
        var yesterday = ApiFactory.DefaultNow.AddDays(-1);
        var original = await BodyTextAsync(await PayAsync(student.Id, Body(branch, 2000, yesterday), "late-retry"));
        Factory.Clock.Advance(TimeSpan.FromDays(3));
        await FlushRedisAsync();

        var replay = await PayAsync(student.Id, Body(branch, 2000, yesterday), "late-retry");

        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Equal(original, await BodyTextAsync(replay));
    }

    [Fact]
    public async Task A_full_receipt_series_returns_422_and_takes_no_money()
    {
        var (branch, student) = await ScenarioAsync();
        await ExecuteAsync($"UPDATE branch_receipt_counters SET last_serial = 9999999 WHERE branch_id = '{branch.Id}'");

        await (await PayAsync(student.Id, Body(branch, 100)))
            .ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "RECEIPT_SERIES_EXHAUSTED");

        Assert.Equal(0, (await LedgerAsync(student.Id)).Student.PaidAmount);
        Assert.Equal(9999999, await CounterAsync(branch));
    }

    [Fact]
    public async Task The_receipt_has_everything_a_printout_needs()
    {
        var mirpur = await BranchAsync();
        var uttara = await BranchAsync("Uttara", "002");
        var student = await StudentAsync(mirpur, await ProgramAsync());
        var paid = await PayOkAsync(student.Id, Body(uttara, 5000));

        var response = await Client.GetAsync(new Uri($"/payments/{paid.Payment.Id}", UriKind.Relative));

        var receipt = await response.ShouldBeAsync<ReceiptDto>(HttpStatusCode.OK);
        Assert.Equal(new ReceiptDto(paid.Payment.Id, "0020000001", 5000, ApiFactory.DefaultNow, ApiFactory.DefaultNow,
            10300, "Active", student.Id, "Rahim Uddin", student.RegistrationNo, "HSC 2027", uttara.Id, "Uttara", "002"), receipt);
        using var json = JsonDocument.Parse(await BodyTextAsync(response));
        Assert.Equal("2026-12-10T12:00:00+06:00", json.RootElement.GetProperty("receivedAt").GetString()); // Dhaka time
    }

    [Fact]
    public async Task An_unknown_receipt_returns_404()
    {
        await (await Client.GetAsync(new Uri($"/payments/{Guid.NewGuid()}", UriKind.Relative)))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "PAYMENT_NOT_FOUND");
    }

    [Theory]
    [InlineData("PUT")]
    [InlineData("PATCH")]
    [InlineData("DELETE")]
    public async Task Payments_cannot_be_edited_or_deleted(string method)
    {
        var (branch, student) = await ScenarioAsync();
        var paid = await PayOkAsync(student.Id, Body(branch, 5000));

        foreach (var path in new[] { $"/payments/{paid.Payment.Id}", $"/students/{student.Id}/payments" })
        {
            var request = new HttpRequestMessage(new HttpMethod(method), new Uri(path, UriKind.Relative))
            {
                Content = new StringContent("""{"amount": 1}""", System.Text.Encoding.UTF8, "application/json"),
            };
            Assert.Equal(HttpStatusCode.MethodNotAllowed, (await Client.SendAsync(request)).StatusCode);
        }

        Assert.Equal(5000, (await LedgerAsync(student.Id)).Payments.Single().Amount);
    }

    [Fact]
    public async Task The_ledger_lists_payments_newest_first()
    {
        var (branch, student) = await ScenarioAsync();
        await PayOkAsync(student.Id, Body(branch, 1000));
        Factory.Clock.Advance(TimeSpan.FromMinutes(1));
        // Backdated, but entered later: the ledger follows entry order.
        await PayOkAsync(student.Id, Body(branch, 2000, ApiFactory.DefaultNow.AddHours(-3)));

        var ledger = await LedgerAsync(student.Id);

        Assert.Equal([2000L, 1000L], ledger.Payments.Select(p => p.Amount));
        Assert.Equal([12300L, 14300L], ledger.Payments.Select(p => p.DueAfter));
    }
}
