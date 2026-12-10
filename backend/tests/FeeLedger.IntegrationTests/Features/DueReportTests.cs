using System.Net;
using FeeLedger.IntegrationTests.Fixtures;
using FeeLedger.IntegrationTests.Support;

namespace FeeLedger.IntegrationTests.Features;

/// <summary>FR-DR-01..04: what a branch's students owe, by program, now or as of a Dhaka day.</summary>
public class DueReportTests(ApiFactory factory) : PaymentTestBase(factory)
{
    private static readonly TimeSpan Dhaka = TimeSpan.FromHours(6);

    private sealed record RowDto(Guid ProgramId, string Name, int Students, long Payable, long Paid, long Due, int StudentsWithDue);

    private sealed record TotalsDto(int Students, long Payable, long Paid, long Due, int StudentsWithDue);

    private sealed record ReportDto(Guid BranchId, string BranchName, string BranchCode, string? AsOf, List<RowDto> Programs,
        TotalsDto Totals);

    private async Task<ReportDto> ReportAsync(BranchDto branch, string? asOf = null) =>
        await (await Client.GetAsync(new Uri($"/branches/{branch.Id}/due-report{(asOf is null ? "" : $"?asOf={asOf}")}",
            UriKind.Relative))).ShouldBeAsync<ReportDto>(HttpStatusCode.OK);

    private Task<HttpResponseMessage> ReverseAsync(Guid paymentId, BranchDto branch) =>
        Client.PostJsonAsync($"/payments/{paymentId}/reversal", new { reason = "Wrong student selected", branchId = branch.Id },
            Guid.NewGuid().ToString());

    /// <summary>
    /// 10 Dec: Mirpur admits A and B (HSC) and C (SSC); Uttara admits D (HSC). A pays 5,000 at Mirpur,
    /// B pays 3,000 at Uttara. 11 Dec: A pays 2,000; B's payment is reversed; Mirpur admits E (HSC);
    /// C pays in full, backdated to 10 Dec 20:00.
    /// </summary>
    private async Task<(BranchDto Mirpur, BranchDto Uttara, ProgramDto Hsc, ProgramDto Ssc)> HistoryAsync()
    {
        var mirpur = await BranchAsync();
        var uttara = await BranchAsync("Uttara", "002");
        var hsc = await ProgramAsync();
        var ssc = await ProgramAsync("SSC 2027");
        var a = await StudentAsync(mirpur, hsc, "01712345601");
        var b = await StudentAsync(mirpur, hsc, "01712345602");
        var c = await StudentAsync(mirpur, ssc, "01712345603");
        var d = await StudentAsync(uttara, hsc, "01712345604");
        await PayOkAsync(a.Id, Body(mirpur, 5000));
        var bPaid = await PayOkAsync(b.Id, Body(uttara, 3000));
        await PayOkAsync(d.Id, Body(uttara, 1000));

        Factory.Clock.Set(new DateTimeOffset(2026, 12, 11, 10, 0, 0, Dhaka));
        await PayOkAsync(a.Id, Body(mirpur, 2000));
        Assert.Equal(HttpStatusCode.Created, (await ReverseAsync(bPaid.Payment.Id, mirpur)).StatusCode);
        await StudentAsync(mirpur, hsc, "01712345605");
        await PayOkAsync(c.Id, Body(mirpur, Payable, new DateTimeOffset(2026, 12, 10, 20, 0, 0, Dhaka)));
        return (mirpur, uttara, hsc, ssc);
    }

    [Fact]
    public async Task The_current_report_counts_payments_at_any_branch_under_the_admission_branch()
    {
        var (mirpur, _, hsc, ssc) = await HistoryAsync();

        var report = await ReportAsync(mirpur);

        Assert.Null(report.AsOf);
        Assert.Equal((mirpur.Id, "Mirpur", "001"), (report.BranchId, report.BranchName, report.BranchCode));
        Assert.Equal(
            [
                new RowDto(hsc.Id, "HSC 2027", 3, 3 * Payable, 7000, 3 * Payable - 7000, 3),
                new RowDto(ssc.Id, "SSC 2027", 1, Payable, Payable, 0, 0),
            ],
            report.Programs);
        Assert.Equal(new TotalsDto(4, 4 * Payable, Payable + 7000, 3 * Payable - 7000, 3), report.Totals);
    }

    [Fact]
    public async Task As_of_a_day_leaves_out_later_admissions_payments_and_reversals_but_counts_backdated_payments()
    {
        var (mirpur, _, hsc, ssc) = await HistoryAsync();

        var tenth = await ReportAsync(mirpur, "2026-12-10");

        Assert.Equal("2026-12-10", tenth.AsOf);
        Assert.Equal(
            [
                // A's 5,000 and B's 3,000 (reversed only on the 11th); E not admitted yet.
                new RowDto(hsc.Id, "HSC 2027", 2, 2 * Payable, 8000, 2 * Payable - 8000, 2),
                // C's payment was entered on the 11th but received on the 10th (D-55).
                new RowDto(ssc.Id, "SSC 2027", 1, Payable, Payable, 0, 0),
            ],
            tenth.Programs);

        var current = await ReportAsync(mirpur);
        var eleventh = await ReportAsync(mirpur, "2026-12-11");
        Assert.Equal(current.Programs, eleventh.Programs);
        Assert.Equal(current.Totals, eleventh.Totals);

        var ninth = await ReportAsync(mirpur, "2026-12-09");
        Assert.Empty(ninth.Programs);
        Assert.Equal(new TotalsDto(0, 0, 0, 0, 0), ninth.Totals);
    }

    [Fact]
    public async Task Another_branch_sees_only_its_own_admissions()
    {
        var (_, uttara, hsc, _) = await HistoryAsync();

        var report = await ReportAsync(uttara);

        Assert.Equal([new RowDto(hsc.Id, "HSC 2027", 1, Payable, 1000, Payable - 1000, 1)], report.Programs);
    }

    [Theory]
    [InlineData("2026-02-30")]
    [InlineData("11/12/2026")]
    public async Task A_bad_asOf_is_400_INVALID_DATE(string asOf)
    {
        var branch = await BranchAsync();

        var problem = await (await Client.GetAsync(new Uri($"/branches/{branch.Id}/due-report?asOf={asOf}", UriKind.Relative)))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "INVALID_DATE");

        Assert.True(problem.Errors!.ContainsKey("asOf"));
    }

    [Fact]
    public async Task An_unknown_branch_is_404()
    {
        await (await Client.GetAsync(new Uri($"/branches/{Guid.NewGuid()}/due-report", UriKind.Relative)))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "BRANCH_NOT_FOUND");
    }
}
