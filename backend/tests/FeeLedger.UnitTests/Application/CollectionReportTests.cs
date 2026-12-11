using System.Text;
using FeeLedger.Application.Common.Errors;
using FeeLedger.Application.Features.Reports;

namespace FeeLedger.UnitTests.Application;

public class CollectionReportTests
{
    private static readonly DateTimeOffset Morning = new(2026, 12, 10, 9, 30, 0, TimeSpan.FromHours(6));

    private static CollectionReportResponse Report() => new(
        Guid.NewGuid(), "Mirpur", "001", new DateOnly(2026, 12, 10),
        new CollectionSummary(2, 8000, 1, 2000, 6000,
            [new("Cash", 1, 5000, 2000, 3000), new("bKash", 1, 3000, 0, 3000)]),
        [
            new(Guid.NewGuid(), "0010000041", Guid.NewGuid(), "রহিম উদ্দিন", "0012600001", 5000, Morning, "Cash", null,
                "Salma"),
            new(Guid.NewGuid(), "0010000042", Guid.NewGuid(), "Karim, Jr.", "0012600002", 3000, Morning.AddHours(1),
                "bKash", "8N7A6D5", null),
        ],
        [
            new(Guid.NewGuid(), Guid.NewGuid(), "0010000007", Guid.NewGuid(), "Nadia", "0012600003", 2000,
                "=HYPERLINK(\"x\") said \"wrong\"", Morning.AddHours(2), Morning.AddDays(-1), "Uttara", "Cash", null),
        ]);

    [Fact]
    public void The_file_starts_with_a_UTF8_BOM_and_keeps_Bangla_text()
    {
        var bytes = CollectionCsv.ToBytes(Report());

        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes[..3]);
        Assert.Contains("রহিম উদ্দিন", Encoding.UTF8.GetString(bytes[3..]), StringComparison.Ordinal);
    }

    [Fact]
    public void Rows_use_Dhaka_time_negative_reversals_and_a_summary()
    {
        var lines = CollectionCsv.ToText(Report()).Split("\r\n");

        Assert.Equal("Type,Receipt no,Registration no,Student,Amount,Time (Dhaka),Reason,Original payment time (Dhaka),Reversed at branch,Method,Transaction id,Cashier", lines[0]);
        Assert.Equal("Payment,0010000041,0012600001,রহিম উদ্দিন,5000,2026-12-10 09:30:00,,,,Cash,,Salma", lines[1]);
        Assert.Equal("Payment,0010000042,0012600002,\"Karim, Jr.\",3000,2026-12-10 10:30:00,,,,bKash,8N7A6D5,", lines[2]);
        Assert.Equal("Reversal,0010000007,0012600003,Nadia,-2000,2026-12-10 11:30:00,\"'=HYPERLINK(\"\"x\"\") said \"\"wrong\"\"\",2026-12-09 09:30:00,Uttara,Cash,,", lines[3]);
        Assert.Equal("", lines[4]);
        Assert.Equal(["Branch,Mirpur (001)", "Date,2026-12-10", "Payments,2", "Gross collected,8000", "Reversals,1",
            "Total reversed,2000", "Net cash,6000", "Net Cash,3000", "Net bKash,3000", ""], lines[5..]);
    }

    [Fact]
    public void The_file_name_has_branch_code_and_date()
    {
        Assert.Equal("collection-001-2026-12-10.csv", CollectionCsv.FileName(Report()));
    }

    [Theory]
    [InlineData(null, "2026-12-11")] // 2026-12-10 18:30 UTC is already 11 Dec in Dhaka
    [InlineData("", "2026-12-11")]
    [InlineData("2026-12-09", "2026-12-09")]
    [InlineData("2024-02-29", "2024-02-29")]
    public void A_missing_date_means_today_in_Dhaka(string? input, string expected)
    {
        var clock = new FixedClock(new DateTimeOffset(2026, 12, 10, 18, 30, 0, TimeSpan.Zero));

        Assert.Equal(DateOnly.Parse(expected, System.Globalization.CultureInfo.InvariantCulture),
            GetCollectionReportHandler.ParseDate(input, clock));
    }

    [Theory]
    [InlineData("2026-13-01")]
    [InlineData("2026-02-30")]
    [InlineData("10-12-2026")]
    [InlineData("2026-12-10T00:00")]
    [InlineData("yesterday")]
    public void A_bad_date_is_INVALID_DATE(string input)
    {
        var error = Assert.Throws<BadRequestException>(() =>
            GetCollectionReportHandler.ParseDate(input, TimeProvider.System));

        Assert.Equal(ErrorCodes.InvalidDate, error.Code);
        Assert.Contains("date", error.Errors!.Keys);
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
