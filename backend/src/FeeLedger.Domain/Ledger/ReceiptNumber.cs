using System.Globalization;
using FeeLedger.Domain.Branches;
using FeeLedger.Domain.Common;

namespace FeeLedger.Domain.Ledger;

/// <summary>
/// Receipt number <c>{branchCode:000}{serial:0000000}</c>, e.g. <c>0010000042</c> (FR-RC-01, BR-12):
/// the branch that took the money and that branch's gap-free serial. Never re-used, even after a
/// reversal (FR-RC-04).
/// </summary>
public static class ReceiptNumber
{
    public const int Length = 10;

    public static string Format(short branchCode, long serial)
    {
        if (branchCode is < BranchCode.Min or > BranchCode.Max)
        {
            throw new DomainException("Branch code must be between 001 and 999.");
        }

        if (serial is < 1 or > BranchReceiptCounter.MaxSerial)
        {
            throw new DomainException($"Receipt serial must be between 1 and {BranchReceiptCounter.MaxSerial}.");
        }

        return string.Create(CultureInfo.InvariantCulture, $"{branchCode:D3}{serial:D7}");
    }
}
