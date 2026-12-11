using FeeLedger.Application.Common.Errors;
using FeeLedger.Infrastructure.Persistence.Configurations;

namespace FeeLedger.Infrastructure.Persistence;

/// <summary>
/// Maps named database constraints to client-facing errors. Handlers pre-check for friendly
/// messages; these constraints are the race-safe backstop and must give the same code.
/// Feature phases add an entry next to each unique/check constraint they create.
/// </summary>
internal static class ConstraintErrors
{
    internal readonly record struct ConstraintError(string Code, string Message, string? Field = null);

    private static readonly Dictionary<string, ConstraintError> Map = new(StringComparer.Ordinal)
    {
        [BranchConfiguration.NameUniqueIndex] = new(ErrorCodes.BranchNameTaken, "A branch with this name already exists.", "name"),
        [BranchConfiguration.CodeUniqueIndex] = new(ErrorCodes.BranchCodeTaken, "Another branch already uses this code.", "code"),
        [ProgramConfiguration.NameUniqueIndex] = new(ErrorCodes.ProgramNameTaken, "A program with this name already exists.", "name"),
        [CourseConfiguration.NameUniqueIndex] = new(ErrorCodes.Conflict, "Course names must be unique within a program.", "courses"),
        [BranchRegistrationCounterConfiguration.SerialRangeCheck] = new(ErrorCodes.RegistrationSeriesExhausted,
            "This branch has used all 99,999 registration numbers for this year."),
        [StudentConfiguration.PaidAmountRangeCheck] = new(ErrorCodes.AmountExceedsDue,
            "The amount is more than the student's current due."),
        [BranchReceiptCounterConfiguration.SerialRangeCheck] = new(ErrorCodes.ReceiptSeriesExhausted,
            "This branch has used all 9,999,999 receipt numbers."),
        [ReversalConfiguration.PaymentUniqueIndex] = new(ErrorCodes.PaymentAlreadyReversed,
            "This payment was already reversed. A payment can be reversed only once."),
        [PaymentConfiguration.TransactionUniqueIndex] = new(ErrorCodes.TransactionIdUsed,
            "This transaction id is already on another receipt.", "transactionId"),
        [CashierConfiguration.NameUniqueIndex] = new(ErrorCodes.CashierNameTaken,
            "This branch already has a cashier with this name.", "name"),
    };

    public static bool TryGet(string? constraintName, out ConstraintError error)
    {
        if (constraintName is not null && Map.TryGetValue(constraintName, out error))
        {
            return true;
        }

        error = default;
        return false;
    }
}
