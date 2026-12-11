using System.Net;
using System.Text;
using FeeLedger.IntegrationTests.Fixtures;
using FeeLedger.IntegrationTests.Support;

namespace FeeLedger.IntegrationTests.Features;

/// <summary>FR-CL-01..07, BR-09, BR-13: the daily collection report by branch and Dhaka date.</summary>
public class CollectionReportTests(ApiFactory factory) : PaymentTestBase(factory)
{
    private static readonly TimeSpan Dhaka = TimeSpan.FromHours(6);

    private sealed record SummaryDto(int PaymentCount, long GrossCollected, int ReversalCount, long TotalReversed, long NetCash);

    private sealed record PaymentRowDto(Guid PaymentId, string ReceiptNo, Guid StudentId, string StudentName,
        string RegistrationNo, long Amount, DateTimeOffset ReceivedAt);

    private sealed record ReversalRowDto(Guid ReversalId, Guid PaymentId, string ReceiptNo, string StudentName,
        long Amount, string Reason, DateTimeOffset ReversedAt, DateTimeOffset PaymentReceivedAt, string ReversingBranchName);

    private sealed record ReportDto(Guid BranchId, string BranchName, string BranchCode, string Date, SummaryDto Summary,
        List<PaymentRowDto> Payments, List<ReversalRowDto> Reversals);

    private Task<HttpResponseMessage> GetAsync(BranchDto branch, string? query) =>
        Client.GetAsync(new Uri($"/branches/{branch.Id}/collections{query}", UriKind.Relative));

    private async Task<ReportDto> ReportAsync(BranchDto branch, string date) =>
        await (await GetAsync(branch, $"?date={date}")).ShouldBeAsync<ReportDto>(HttpStatusCode.OK);

    private async Task<string> RawReportAsync(BranchDto branch, string date)
    {
        var response = await GetAsync(branch, $"?date={date}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadAsStringAsync();
    }

    private async Task ReverseAsync(Guid paymentId, BranchDto branch, string reason = "Wrong student selected") =>
        Assert.Equal(HttpStatusCode.Created, (await Client.PostJsonAsync($"/payments/{paymentId}/reversal",
            new { reason, branchId = branch.Id }, Guid.NewGuid().ToString())).StatusCode);

    [Fact]
    public async Task Payments_at_23_59_59_and_00_00_00_Dhaka_land_on_their_own_days()
    {
        var (branch, student) = await ScenarioAsync();
        Factory.Clock.Set(new DateTimeOffset(2026, 12, 11, 10, 0, 0, Dhaka));
        var lateNight = await PayOkAsync(student.Id, Body(branch, 1000, new DateTimeOffset(2026, 12, 10, 23, 59, 59, Dhaka)));
        var midnight = await PayOkAsync(student.Id, Body(branch, 2000, new DateTimeOffset(2026, 12, 11, 0, 0, 0, Dhaka)));

        var tenth = await ReportAsync(branch, "2026-12-10");
        var eleventh = await ReportAsync(branch, "2026-12-11");

        Assert.Equal([lateNight.Payment.Id], tenth.Payments.Select(p => p.PaymentId));
        Assert.Equal([midnight.Payment.Id], eleventh.Payments.Select(p => p.PaymentId));
        Assert.Equal(new SummaryDto(1, 1000, 0, 0, 1000), tenth.Summary);
        Assert.Equal(new SummaryDto(1, 2000, 0, 0, 2000), eleventh.Summary);
    }

    [Fact]
    public async Task A_later_reversal_at_another_branch_counts_today_under_the_original_branch_and_leaves_yesterday_alone()
    {
        var mirpur = await BranchAsync();
        var uttara = await BranchAsync("Uttara", "002");
        var student = await StudentAsync(mirpur, await ProgramAsync());
        var paid = await PayOkAsync(student.Id, Body(mirpur, 5000)); // 10 Dec, 12:00 Dhaka
        await PayOkAsync(student.Id, Body(mirpur, 1500));
        var before = await RawReportAsync(mirpur, "2026-12-10");

        Factory.Clock.Set(new DateTimeOffset(2026, 12, 11, 15, 0, 0, Dhaka));
        await ReverseAsync(paid.Payment.Id, uttara);

        Assert.Equal(before, await RawReportAsync(mirpur, "2026-12-10")); // FR-CL-05: byte-identical
        var today = await ReportAsync(mirpur, "2026-12-11");
        Assert.Empty(today.Payments);
        var row = Assert.Single(today.Reversals);
        Assert.Equal((paid.Payment.Id, "0010000001", 5000L, "Wrong student selected", "Uttara"),
            (row.PaymentId, row.ReceiptNo, row.Amount, row.Reason, row.ReversingBranchName));
        Assert.Equal(new DateTimeOffset(2026, 12, 11, 15, 0, 0, Dhaka), row.ReversedAt);
        Assert.Equal(new DateTimeOffset(2026, 12, 10, 12, 0, 0, Dhaka), row.PaymentReceivedAt);
        Assert.Equal(new SummaryDto(0, 0, 1, 5000, -5000), today.Summary);

        var uttaraToday = await ReportAsync(uttara, "2026-12-11");
        Assert.Equal(new SummaryDto(0, 0, 0, 0, 0), uttaraToday.Summary);
    }

    [Fact]
    public async Task A_day_with_payments_and_reversals_shows_rows_and_totals()
    {
        var (branch, student) = await ScenarioAsync();
        var other = await StudentAsync(branch, await ProgramAsync("SSC 2027"), "01812345678");
        var first = await PayOkAsync(student.Id, Body(branch, 5000));
        Factory.Clock.Advance(TimeSpan.FromMinutes(5));
        await PayOkAsync(other.Id, Body(branch, 3000));
        Factory.Clock.Advance(TimeSpan.FromMinutes(5));
        await ReverseAsync(first.Payment.Id, branch);

        var report = await ReportAsync(branch, "2026-12-10");

        Assert.Equal((branch.Id, "Mirpur", "001", "2026-12-10"),
            (report.BranchId, report.BranchName, report.BranchCode, report.Date));
        Assert.Equal(["0010000001", "0010000002"], report.Payments.Select(p => p.ReceiptNo));
        Assert.Equal((student.Id, "Rahim Uddin", student.RegistrationNo),
            (report.Payments[0].StudentId, report.Payments[0].StudentName, report.Payments[0].RegistrationNo));
        Assert.Equal(new SummaryDto(2, 8000, 1, 5000, 3000), report.Summary);
    }

    [Fact]
    public async Task No_date_means_today_in_Dhaka()
    {
        var (branch, student) = await ScenarioAsync();
        Factory.Clock.Set(new DateTimeOffset(2026, 12, 10, 18, 30, 0, TimeSpan.Zero)); // 11 Dec 00:30 Dhaka
        await PayOkAsync(student.Id, Body(branch, 1000));

        var report = await (await GetAsync(branch, "")).ShouldBeAsync<ReportDto>(HttpStatusCode.OK);

        Assert.Equal("2026-12-11", report.Date);
        Assert.Single(report.Payments);
    }

    [Fact]
    public async Task The_CSV_has_a_BOM_a_file_name_and_the_same_numbers()
    {
        var (branch, student) = await ScenarioAsync();
        await PayOkAsync(student.Id, Body(branch, 5000));

        var response = await GetAsync(branch, "?date=2026-12-10&format=csv");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/csv", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("utf-8", response.Content.Headers.ContentType?.CharSet);
        Assert.Equal("collection-001-2026-12-10.csv", response.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes[..3]);
        var lines = Encoding.UTF8.GetString(bytes[3..]).Split("\r\n");
        Assert.Equal($"Payment,0010000001,{student.RegistrationNo},Rahim Uddin,5000,2026-12-10 12:00:00,,,,Cash,,", lines[1]);
        Assert.Contains("Net cash,5000", lines);
    }

    [Theory]
    [InlineData("?date=2026-02-30")]
    [InlineData("?date=10-12-2026")]
    [InlineData("?date=today")]
    public async Task A_bad_date_is_400_INVALID_DATE(string query)
    {
        var branch = await BranchAsync();

        var problem = await (await GetAsync(branch, query)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "INVALID_DATE");

        Assert.Equal(["Date must be a real calendar date written as YYYY-MM-DD, for example 2026-12-10."],
            problem.Errors!["date"]);
    }

    [Fact]
    public async Task Unknown_branch_is_404_and_unknown_format_is_400()
    {
        var branch = await BranchAsync();

        await (await Client.GetAsync(new Uri($"/branches/{Guid.NewGuid()}/collections?date=2026-12-10", UriKind.Relative)))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "BRANCH_NOT_FOUND");
        var problem = await (await GetAsync(branch, "?date=2026-12-10&format=xlsx"))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        Assert.Equal(["Format must be json or csv."], problem.Errors!["format"]);
    }
}
