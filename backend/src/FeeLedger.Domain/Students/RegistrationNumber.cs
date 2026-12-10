using System.Globalization;
using FeeLedger.Domain.Branches;
using FeeLedger.Domain.Common;

namespace FeeLedger.Domain.Students;

/// <summary>
/// Registration number <c>{branchCode:000}{yy}{serial:00000}</c>, e.g. <c>0012600001</c>: the
/// admitting branch, the two-digit Dhaka year of admission, and a serial that restarts each year
/// per branch (FR-AD-09). Ten digits, the same length as a receipt number, and never re-used.
/// </summary>
public static class RegistrationNumber
{
    public const int Length = 10;

    /// <summary>A branch can admit up to 99,999 students in one calendar year.</summary>
    public const int MaxSerial = 99_999;

    public static string Format(short branchCode, int year, int serial)
    {
        if (branchCode is < BranchCode.Min or > BranchCode.Max)
        {
            throw new DomainException("Branch code must be between 001 and 999.");
        }

        if (serial is < 1 or > MaxSerial)
        {
            throw new DomainException($"Registration serial must be between 1 and {MaxSerial}.");
        }

        return string.Create(CultureInfo.InvariantCulture, $"{branchCode:D3}{year % 100:D2}{serial:D5}");
    }
}
