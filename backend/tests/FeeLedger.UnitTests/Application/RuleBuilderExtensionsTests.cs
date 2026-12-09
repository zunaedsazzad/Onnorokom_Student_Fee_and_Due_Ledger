using FeeLedger.Application.Common.Validation;
using FluentValidation;

namespace FeeLedger.UnitTests.Application;

public class RuleBuilderExtensionsTests
{
    private sealed record Sample(decimal Amount, decimal? OptionalAmount, decimal Percent, string? Mobile);

    private sealed class SampleValidator : AbstractValidator<Sample>
    {
        public SampleValidator()
        {
            RuleFor(x => x.Amount).WholeTaka();
            RuleFor(x => x.OptionalAmount).WholeTaka();
            RuleFor(x => x.Percent).MaxTwoDecimals();
            RuleFor(x => x.Mobile).BangladeshiMobile();
        }
    }

    private static readonly SampleValidator Validator = new();

    [Theory]
    [InlineData("1500", true)]
    [InlineData("0", true)]
    [InlineData("1500.0", true)] // 1500.0 is still whole taka
    [InlineData("1500.50", false)]
    [InlineData("0.01", false)]
    public void WholeTaka(string amount, bool valid)
    {
        var result = Validator.Validate(new Sample(decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture), null, 0, "01712345678"));

        Assert.Equal(valid, result.Errors.All(e => e.PropertyName != nameof(Sample.Amount)));
    }

    [Fact]
    public void WholeTaka_allows_missing_optional_amounts()
    {
        var result = Validator.Validate(new Sample(1, null, 0, "01712345678"));

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData("15", true)]
    [InlineData("12.5", true)]
    [InlineData("33.33", true)]
    [InlineData("12.345", false)]
    public void MaxTwoDecimals(string percent, bool valid)
    {
        var result = Validator.Validate(new Sample(1, null, decimal.Parse(percent, System.Globalization.CultureInfo.InvariantCulture), "01712345678"));

        Assert.Equal(valid, result.IsValid);
    }

    [Fact]
    public void BangladeshiMobile_rejects_bad_numbers_with_a_readable_message()
    {
        var result = Validator.Validate(new Sample(1, null, 0, "12345"));

        var error = Assert.Single(result.Errors);
        Assert.Equal("Mobile must be a Bangladeshi mobile number like 01712345678.", error.ErrorMessage);
    }
}
