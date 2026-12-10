using FeeLedger.Domain.Branches;
using FeeLedger.Domain.Common;

namespace FeeLedger.UnitTests.Domain;

public class BranchTests
{
    [Theory]
    [InlineData("001", 1)]
    [InlineData("042", 42)]
    [InlineData("999", 999)]
    public void Valid_codes_parse(string input, short expected)
    {
        Assert.True(BranchCode.TryParse(input, out var code));
        Assert.Equal(expected, code);
    }

    [Theory]
    [InlineData("000")]
    [InlineData("0a1")]
    [InlineData("1")]
    [InlineData("01")]
    [InlineData("1000")]
    [InlineData(" 01")]
    [InlineData("-01")]
    [InlineData("١٢٣")] // non-ASCII digits
    [InlineData(null)]
    public void Invalid_codes_are_rejected(string? input) =>
        Assert.False(BranchCode.TryParse(input, out _));

    [Theory]
    [InlineData(1, "001")]
    [InlineData(42, "042")]
    [InlineData(999, "999")]
    public void Codes_format_with_three_digits(short code, string expected) =>
        Assert.Equal(expected, BranchCode.Format(code));

    [Fact]
    public void Create_normalises_the_name_and_makes_an_empty_receipt_counter()
    {
        var now = DateTimeOffset.UnixEpoch;

        var branch = Branch.Create("  Mirpur \t DOHS ", 1, now);

        Assert.Equal("Mirpur DOHS", branch.Name);
        Assert.Equal(now, branch.CreatedAt);
        Assert.Equal(branch.Id, branch.ReceiptCounter.BranchId);
        Assert.Equal(0, branch.ReceiptCounter.LastSerial);
    }

    [Theory]
    [InlineData("   ", 1)]
    [InlineData("Mirpur", 0)]
    [InlineData("Mirpur", 1000)]
    public void Create_rejects_invalid_input(string name, short code) =>
        Assert.Throws<DomainException>(() => Branch.Create(name, code, DateTimeOffset.UnixEpoch));
}
