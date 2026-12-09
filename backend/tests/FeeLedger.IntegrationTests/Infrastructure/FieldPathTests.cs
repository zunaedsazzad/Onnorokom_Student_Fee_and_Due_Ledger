using FeeLedger.Api.Infrastructure;

namespace FeeLedger.IntegrationTests.Infrastructure;

public class FieldPathTests
{
    [Theory]
    [InlineData("Amount", "amount")]
    [InlineData("DiscountPercent", "discountPercent")]
    [InlineData("Courses[0].Fee", "courses[0].fee")]
    [InlineData("", "body")]
    public void Validator_property_paths_become_camel_case(string input, string expected) =>
        Assert.Equal(expected, FieldPath.ToCamelCase(input));

    [Theory]
    [InlineData("$.amount", "amount")]
    [InlineData("$.courses[1].fee", "courses[1].fee")]
    [InlineData("$", "body")]
    [InlineData(null, "body")]
    public void Json_paths_become_field_keys(string? input, string expected) =>
        Assert.Equal(expected, FieldPath.FromJsonPath(input));
}
