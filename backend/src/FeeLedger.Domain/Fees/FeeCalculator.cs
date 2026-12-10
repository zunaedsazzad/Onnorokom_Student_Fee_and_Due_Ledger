using FeeLedger.Domain.Common;
using FeeLedger.Domain.Programs;

namespace FeeLedger.Domain.Fees;

/// <summary>One course's fee, its share of the discount, and what is left to pay (whole taka).</summary>
public sealed record FeeLine(long Fee, long Discount, long Payable);

/// <summary>Course-wise lines in input order, plus totals. Parts always add up to the totals.</summary>
public sealed record FeeBreakdown(IReadOnlyList<FeeLine> Lines, long TotalFee, long TotalDiscount, long TotalPayable);

/// <summary>
/// The fee rules BR-04..BR-06. The frontend preview (<c>shared/lib/fees.ts</c>) is a line-by-line
/// mirror, and both are checked against <c>contracts/fee-calculation.vectors.json</c> (FR-AD-07).
/// </summary>
public static class FeeCalculator
{
    /// <summary>
    /// BR-04: total discount = total fee × percent ÷ 100, rounded to whole taka with .5 going up.
    /// BR-05: payable = fee − discount. BR-06: the total discount is split across courses in
    /// proportion to their fees by largest remainder; equal remainders go to the larger fee, then to
    /// the earlier course. Each course's share never exceeds its fee.
    /// </summary>
    public static FeeBreakdown Calculate(IReadOnlyList<long> fees, decimal discountPercent)
    {
        ArgumentNullException.ThrowIfNull(fees);
        EnsureValidPercent(discountPercent);
        if (fees.Count == 0)
        {
            throw new DomainException("At least one course is needed to calculate fees.");
        }

        long totalFee = 0;
        foreach (var fee in fees)
        {
            if (fee is < 0 or > Course.MaxFee)
            {
                throw new DomainException($"A course fee must be between 0 and {Course.MaxFee} taka.");
            }

            totalFee += fee;
        }

        // decimal maths exactly as BR-04 states it; MidpointRounding.AwayFromZero = ".5 goes up".
        var totalDiscount = (long)Math.Round(totalFee * discountPercent / 100m, 0, MidpointRounding.AwayFromZero);

        var shares = new long[fees.Count];
        var remainders = new long[fees.Count];
        long allocated = 0;
        if (totalFee > 0)
        {
            for (var i = 0; i < fees.Count; i++)
            {
                // ≤ 5·10⁸ × 10⁷ = 5·10¹⁵: fits in long (and in a JS safe integer, for the mirror).
                var numerator = totalDiscount * fees[i];
                shares[i] = numerator / totalFee;
                remainders[i] = numerator % totalFee;
                allocated += shares[i];
            }
        }

        var leftover = totalDiscount - allocated; // < number of courses
        var order = Enumerable.Range(0, fees.Count)
            .OrderByDescending(i => remainders[i])
            .ThenByDescending(i => fees[i])
            .ThenBy(i => i);
        foreach (var i in order.Take((int)leftover))
        {
            shares[i]++;
        }

        var lines = new FeeLine[fees.Count];
        for (var i = 0; i < fees.Count; i++)
        {
            lines[i] = new FeeLine(fees[i], shares[i], fees[i] - shares[i]);
        }

        return new FeeBreakdown(lines, totalFee, totalDiscount, totalFee - totalDiscount);
    }

    /// <summary>BR-02: 0–100 with at most two decimal places (15, 12.5, 33.33).</summary>
    public static bool IsValidPercent(decimal percent) =>
        percent is >= 0 and <= 100 && decimal.Round(percent, 2) == percent;

    private static void EnsureValidPercent(decimal percent)
    {
        if (!IsValidPercent(percent))
        {
            throw new DomainException("Discount must be between 0 and 100 with at most 2 decimal places.");
        }
    }
}
