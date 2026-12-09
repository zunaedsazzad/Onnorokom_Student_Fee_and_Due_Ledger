using FeeLedger.Domain.Students;

namespace FeeLedger.UnitTests.Domain;

public class MobileNumberTests
{
    [Theory]
    [InlineData("01712345678", "01712345678")]
    [InlineData("01312345678", "01312345678")]
    [InlineData("01912345678", "01912345678")]
    [InlineData("+8801712345678", "01712345678")]
    [InlineData("8801712345678", "01712345678")]
    [InlineData(" 017-1234-5678 ", "01712345678")]
    [InlineData("+880 1712 345678", "01712345678")]
    public void Accepts_and_normalises_Bangladeshi_mobiles(string input, string expected)
    {
        Assert.True(MobileNumber.TryNormalize(input, out var normalized));
        Assert.Equal(expected, normalized);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("01212345678")] // 012 is not a mobile prefix
    [InlineData("0171234567")] // 10 digits
    [InlineData("017123456789")] // 12 digits
    [InlineData("1712345678")] // missing leading 0
    [InlineData("01712a45678")]
    [InlineData("017+12345678")] // '+' only allowed first
    [InlineData("+8811712345678")] // wrong country code
    public void Rejects_invalid_numbers(string? input)
    {
        Assert.False(MobileNumber.TryNormalize(input, out var normalized));
        Assert.Null(normalized);
    }
}
