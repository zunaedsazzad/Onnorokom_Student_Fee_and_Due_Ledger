using System.Globalization;
using System.Text.Json;
using FeeLedger.Domain.Common;
using FeeLedger.Domain.Fees;

namespace FeeLedger.UnitTests.Domain;

/// <summary>BR-04..BR-06, against the vectors the frontend preview also uses (FR-AD-07).</summary>
public class FeeCalculatorTests
{
    public sealed record VectorLine(long Fee, long Discount, long Payable);

    public sealed record VectorExpected(long TotalFee, long TotalDiscount, long TotalPayable, List<VectorLine> Lines);

    public sealed record Vector(string Name, List<long> Fees, string DiscountPercent, VectorExpected Expected)
    {
        public override string ToString() => Name;
    }

    private sealed record VectorFile(List<Vector> Vectors);

    private static readonly Lazy<List<Vector>> Vectors = new(() =>
    {
        var path = Path.Combine(AppContext.BaseDirectory, "fee-calculation.vectors.json");
        return JsonSerializer.Deserialize<VectorFile>(File.ReadAllText(path), JsonSerializerOptions.Web)!.Vectors;
    });

    public static TheoryData<Vector> AllVectors()
    {
        var data = new TheoryData<Vector>();
        foreach (var vector in Vectors.Value)
        {
            data.Add(vector);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(AllVectors))]
    public void Matches_the_shared_vector(Vector vector)
    {
        var result = FeeCalculator.Calculate(vector.Fees, decimal.Parse(vector.DiscountPercent, CultureInfo.InvariantCulture));

        Assert.Equal(vector.Expected.TotalFee, result.TotalFee);
        Assert.Equal(vector.Expected.TotalDiscount, result.TotalDiscount);
        Assert.Equal(vector.Expected.TotalPayable, result.TotalPayable);
        Assert.Equal(vector.Expected.Lines.Select(l => new FeeLine(l.Fee, l.Discount, l.Payable)), result.Lines);
    }

    [Fact]
    public void The_vector_file_covers_the_requirements_examples()
    {
        Assert.True(Vectors.Value.Count >= 10);
        Assert.Contains(Vectors.Value, v => v.Expected.TotalDiscount == 87 && v.Expected.Lines.All(l => l.Discount == 29));
        Assert.Contains(Vectors.Value, v => v.Fees.SequenceEqual([875L]) && v.Expected.TotalDiscount == 88);
        Assert.Contains(Vectors.Value, v => v.Expected.TotalFee == 18000 && v.Expected.TotalPayable == 15300);
    }

    [Fact]
    public void Invariants_hold_for_random_inputs()
    {
        var random = new Random(20261210); // fixed seed: failures are reproducible
        for (var run = 0; run < 5000; run++)
        {
            var fees = Enumerable.Range(0, random.Next(1, 51))
                .Select(_ => random.Next(4) == 0 ? random.NextInt64(0, 10) : random.NextInt64(0, 10_000_001))
                .ToList();
            var percent = random.Next(0, 10_001) / 100m;

            var result = FeeCalculator.Calculate(fees, percent);

            var context = $"fees=[{string.Join(',', fees)}] percent={percent}";
            Assert.True(result.Lines.Sum(l => l.Discount) == result.TotalDiscount, context);
            Assert.True(result.Lines.Sum(l => l.Payable) == result.TotalPayable, context);
            Assert.True(result.TotalFee - result.TotalDiscount == result.TotalPayable, context);
            Assert.All(result.Lines, l => Assert.True(l.Discount >= 0 && l.Discount <= l.Fee && l.Payable >= 0, context));
            // Integer formula (what the TS mirror uses) agrees with BR-04's decimal maths.
            var bps = (long)(percent * 100);
            Assert.True((result.TotalFee * bps + 5_000) / 10_000 == result.TotalDiscount, context);
        }
    }

    [Theory]
    [InlineData("-0.01")]
    [InlineData("100.01")]
    [InlineData("12.345")]
    public void Invalid_percent_is_rejected(string percent) =>
        Assert.Throws<DomainException>(() =>
            FeeCalculator.Calculate([1000], decimal.Parse(percent, CultureInfo.InvariantCulture)));

    [Fact]
    public void Invalid_fees_are_rejected()
    {
        Assert.Throws<DomainException>(() => FeeCalculator.Calculate([], 10));
        Assert.Throws<DomainException>(() => FeeCalculator.Calculate([-1], 10));
        Assert.Throws<DomainException>(() => FeeCalculator.Calculate([10_000_001], 10));
    }
}
