using System.Net;
using System.Text;
using System.Text.Json;
using FeeLedger.IntegrationTests.Fixtures;
using FeeLedger.IntegrationTests.Support;

namespace FeeLedger.IntegrationTests.Features;

/// <summary>P12 stretch features: EX-10 audit log, EX-03 payment method, EX-02 cashiers, EX-12 CSV export.</summary>
public class StretchFeatureTests(ApiFactory factory) : PaymentTestBase(factory)
{
    private sealed record CashierDto(Guid Id, Guid BranchId, string Name);

    private sealed record TenderPaymentDto(Guid Id, string ReceiptNo, long Amount, string Method, string? TransactionId,
        string? CashierName);

    private sealed record TenderResultDto(TenderPaymentDto Payment, string ReceiptNo, long Due);

    private sealed record AuditDto(DateTimeOffset At, string Action, string EntityType, Guid EntityId, string? Actor,
        JsonElement Changes);

    private sealed record AuditPageDto(List<AuditDto> Items, long TotalItems);

    private sealed record MethodTotalDto(string Method, int PaymentCount, long Collected, long Reversed, long Net);

    private sealed record SummaryDto(long NetCash, List<MethodTotalDto> ByMethod);

    private sealed record CollectionDto(SummaryDto Summary);

    private async Task<CashierDto> CashierAsync(BranchDto branch, string name = "Salma Akter") =>
        await (await Client.PostJsonAsync($"/branches/{branch.Id}/cashiers", new { name }))
            .ShouldBeAsync<CashierDto>(HttpStatusCode.Created);

    private async Task<AuditPageDto> AuditAsync(string query) =>
        await (await Client.GetAsync(new Uri($"/audit-log{query}", UriKind.Relative)))
            .ShouldBeAsync<AuditPageDto>(HttpStatusCode.OK);

    // ── EX-03 payment method ────────────────────────────────────────────────────────────────

    [Fact]
    public async Task A_payment_without_a_method_is_cash_like_before()
    {
        var (branch, student) = await ScenarioAsync();

        var result = await (await PayAsync(student.Id, Body(branch, 1000))).ShouldBeAsync<TenderResultDto>(HttpStatusCode.Created);

        Assert.Equal("Cash", result.Payment.Method);
        Assert.Null(result.Payment.TransactionId);
        Assert.Null(result.Payment.CashierName);
    }

    [Fact]
    public async Task A_mobile_payment_keeps_its_transaction_id_normalised()
    {
        var (branch, student) = await ScenarioAsync();

        var result = await (await PayAsync(student.Id,
                new { amount = 2000, branchId = branch.Id, method = "bkash", transactionId = " 8n7a 6d5x " }))
            .ShouldBeAsync<TenderResultDto>(HttpStatusCode.Created);

        Assert.Equal("bKash", result.Payment.Method);
        Assert.Equal("8N7A6D5X", result.Payment.TransactionId);
    }

    [Theory]
    [InlineData("Nagad", null)]
    [InlineData("Cash", "ABC123")]
    [InlineData("Cheque", null)]
    [InlineData("Card", "bad id!")]
    public async Task Method_and_transaction_id_must_agree(string method, string? transactionId)
    {
        var (branch, student) = await ScenarioAsync();

        await (await PayAsync(student.Id, new { amount = 1000, branchId = branch.Id, method, transactionId }))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        Assert.Equal(0, await PaymentCountAsync());
    }

    [Fact]
    public async Task A_transaction_id_pays_only_one_receipt()
    {
        var (branch, student) = await ScenarioAsync();
        await PayAsync(student.Id, new { amount = 1000, branchId = branch.Id, method = "Nagad", transactionId = "TX1" });

        var problem = await (await PayAsync(student.Id,
                new { amount = 1000, branchId = branch.Id, method = "Nagad", transactionId = "tx1" }))
            .ShouldBeProblemAsync(HttpStatusCode.Conflict, "TRANSACTION_ID_USED");

        Assert.Contains("transactionId", problem.Errors!.Keys);
        Assert.Equal(1, await PaymentCountAsync());
    }

    [Fact]
    public async Task A_plain_cash_retry_keeps_its_old_fingerprint_and_a_changed_method_is_a_reused_key()
    {
        var (branch, student) = await ScenarioAsync();
        var key = Guid.NewGuid().ToString();
        await PayOkAsync(student.Id, Body(branch, 1000), key);

        // Same request, now saying Cash explicitly: the same payment, replayed.
        Assert.Equal(HttpStatusCode.OK, (await PayAsync(student.Id,
            new { amount = 1000, branchId = branch.Id, method = "Cash" }, key)).StatusCode);
        await (await PayAsync(student.Id,
                new { amount = 1000, branchId = branch.Id, method = "Rocket", transactionId = "R1" }, key))
            .ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "IDEMPOTENCY_KEY_REUSED");
    }

    [Fact]
    public async Task The_collection_report_splits_the_day_by_method()
    {
        var (branch, student) = await ScenarioAsync();
        var cash = await PayOkAsync(student.Id, Body(branch, 3000));
        await PayAsync(student.Id, new { amount = 2000, branchId = branch.Id, method = "bKash", transactionId = "B1" });
        await Client.PostJsonAsync($"/payments/{cash.Payment.Id}/reversal",
            new { reason = "Wrong student selected", branchId = branch.Id }, Guid.NewGuid().ToString());

        var report = await (await Client.GetAsync(new Uri($"/branches/{branch.Id}/collections", UriKind.Relative)))
            .ShouldBeAsync<CollectionDto>(HttpStatusCode.OK);

        Assert.Equal(2000, report.Summary.NetCash);
        Assert.Equal(
            [new MethodTotalDto("Cash", 1, 3000, 3000, 0), new MethodTotalDto("bKash", 1, 2000, 0, 2000)],
            report.Summary.ByMethod);
    }

    // ── EX-02 cashiers ─────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task A_branch_keeps_a_cashier_list_with_unique_names()
    {
        var branch = await BranchAsync();
        await CashierAsync(branch, "Salma  Akter ");
        await CashierAsync(branch, "Abir Hasan");

        await (await Client.PostJsonAsync($"/branches/{branch.Id}/cashiers", new { name = "salma akter" }))
            .ShouldBeProblemAsync(HttpStatusCode.Conflict, "CASHIER_NAME_TAKEN");
        var list = await (await Client.GetAsync(new Uri($"/branches/{branch.Id}/cashiers", UriKind.Relative)))
            .ShouldBeAsync<List<CashierDto>>(HttpStatusCode.OK);

        Assert.Equal(["Abir Hasan", "Salma Akter"], list.Select(c => c.Name));
    }

    [Fact]
    public async Task The_cashier_is_on_the_payment_the_receipt_and_the_reversal()
    {
        var (branch, student) = await ScenarioAsync();
        var cashier = await CashierAsync(branch);

        var paid = await (await PayAsync(student.Id, new { amount = 1000, branchId = branch.Id, cashierId = cashier.Id }))
            .ShouldBeAsync<TenderResultDto>(HttpStatusCode.Created);
        var receipt = await (await Client.GetAsync(new Uri($"/payments/{paid.Payment.Id}", UriKind.Relative)))
            .ShouldBeAsync<JsonElement>(HttpStatusCode.OK);
        var reversal = await (await Client.PostJsonAsync($"/payments/{paid.Payment.Id}/reversal",
                new { reason = "Typed the wrong amount", branchId = branch.Id, cashierId = cashier.Id },
                Guid.NewGuid().ToString()))
            .ShouldBeAsync<JsonElement>(HttpStatusCode.Created);

        Assert.Equal("Salma Akter", paid.Payment.CashierName);
        Assert.Equal("Salma Akter", receipt.GetProperty("cashierName").GetString());
        Assert.Equal("Cash", receipt.GetProperty("method").GetString());
        Assert.Equal("Salma Akter", reversal.GetProperty("reversal").GetProperty("cashierName").GetString());
    }

    [Fact]
    public async Task A_cashier_of_another_branch_cannot_take_the_money()
    {
        var (branch, student) = await ScenarioAsync();
        var other = await BranchAsync("Uttara", "002");
        var stranger = await CashierAsync(other);

        await (await PayAsync(student.Id, new { amount = 1000, branchId = branch.Id, cashierId = stranger.Id }))
            .ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "CASHIER_NOT_AT_BRANCH");
        await (await PayAsync(student.Id, new { amount = 1000, branchId = branch.Id, cashierId = Guid.NewGuid() }))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "CASHIER_NOT_FOUND");
        Assert.Equal(0, await PaymentCountAsync());
    }

    // ── EX-10 audit log ────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task A_payment_writes_audit_rows_for_itself_and_the_balance_with_the_cashier()
    {
        var (branch, student) = await ScenarioAsync();
        var cashier = await CashierAsync(branch);
        await PayAsync(student.Id, new { amount = 1500, branchId = branch.Id, cashierId = cashier.Id });

        var payment = Assert.Single((await AuditAsync("?entityType=Payment")).Items);
        var balance = (await AuditAsync($"?entityId={student.Id}")).Items;

        Assert.Equal("Created", payment.Action);
        Assert.Equal("Salma Akter", payment.Actor);
        Assert.Equal(1500, payment.Changes.GetProperty("amount").GetInt64());
        Assert.False(payment.Changes.TryGetProperty("idempotencyKey", out _));

        var update = Assert.Single(balance, a => a.Action == "Updated");
        Assert.Equal("Salma Akter", update.Actor);
        Assert.Equal(0, update.Changes.GetProperty("paidAmount").GetProperty("old").GetInt64());
        Assert.Equal(1500, update.Changes.GetProperty("paidAmount").GetProperty("new").GetInt64());
        Assert.Contains(balance, a => a.Action == "Created"); // the admission
    }

    [Fact]
    public async Task A_fee_change_is_audited_with_old_and_new_fee()
    {
        var program = await ProgramAsync();
        var physics = program.Courses[0];

        Assert.Equal(HttpStatusCode.OK, (await Client.PatchAsync(new Uri($"/courses/{physics.Id}", UriKind.Relative),
            System.Net.Http.Json.JsonContent.Create(new { fee = 6500 }))).StatusCode);

        var change = Assert.Single((await AuditAsync($"?entityId={physics.Id}")).Items, a => a.Action == "Updated");
        Assert.Equal(6000, change.Changes.GetProperty("fee").GetProperty("old").GetInt64());
        Assert.Equal(6500, change.Changes.GetProperty("fee").GetProperty("new").GetInt64());
        Assert.Null(change.Actor);
    }

    [Fact]
    public async Task The_audit_log_is_newest_first_and_read_only()
    {
        await BranchAsync();
        await BranchAsync("Uttara", "002");

        var page = await AuditAsync("?entityType=Branch&size=1");

        Assert.Equal(2, page.TotalItems);
        Assert.Equal("Uttara", page.Items[0].Changes.GetProperty("name").GetString());
        Assert.Equal(HttpStatusCode.MethodNotAllowed,
            (await Client.PostJsonAsync("/audit-log", new { })).StatusCode);
    }

    // ── EX-12 CSV export ───────────────────────────────────────────────────────────────────

    [Fact]
    public async Task The_student_list_exports_every_matching_row_as_csv()
    {
        var branch = await BranchAsync();
        var program = await ProgramAsync();
        await StudentAsync(branch, program, "01712345671");
        await StudentAsync(branch, program, "01712345672");

        var response = await Client.GetAsync(new Uri($"/students?branchId={branch.Id}&size=1&format=csv", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/csv", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("students.csv", response.Content.Headers.ContentDisposition?.FileNameStar
            ?? response.Content.Headers.ContentDisposition?.FileName);
        var lines = Encoding.UTF8.GetString((await response.Content.ReadAsByteArrayAsync())[3..]).Split("\r\n");
        Assert.Equal("Registration no,Student,Mobile,Program,Admission branch,Payable,Paid,Due,Admitted (Dhaka)", lines[0]);
        Assert.Equal(4, lines.Length); // header, two students (not one page of one), trailing newline
        Assert.Contains(",15300,0,15300,", lines[1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_due_report_exports_as_csv_with_totals()
    {
        var (branch, _) = await ScenarioAsync();

        var response = await Client.GetAsync(new Uri($"/branches/{branch.Id}/due-report?format=csv", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var lines = Encoding.UTF8.GetString((await response.Content.ReadAsByteArrayAsync())[3..]).Split("\r\n");
        Assert.Equal("Program,Students,Payable,Paid,Due,Students with due", lines[0]);
        Assert.Equal("HSC 2027,1,15300,0,15300,1", lines[1]);
        Assert.Equal("Total,1,15300,0,15300,1", lines[2]);
        await (await Client.GetAsync(new Uri($"/branches/{branch.Id}/due-report?format=xml", UriKind.Relative)))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
    }
}
