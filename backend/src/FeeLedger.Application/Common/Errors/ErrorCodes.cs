namespace FeeLedger.Application.Common.Errors;

/// <summary>
/// Stable machine-readable error codes returned in the problem+json <c>code</c> field.
/// The catalogue is documented in docs/IMPLEMENTATION_PLAN.md §3.4.
/// </summary>
public static class ErrorCodes
{
    // 400
    public const string ValidationFailed = "VALIDATION_FAILED";
    public const string BadRequest = "BAD_REQUEST";
    public const string IdempotencyKeyRequired = "IDEMPOTENCY_KEY_REQUIRED";
    public const string ReceivedAtInFuture = "RECEIVED_AT_IN_FUTURE";
    public const string InvalidDate = "INVALID_DATE";

    // 413
    public const string RequestTooLarge = "REQUEST_TOO_LARGE";

    // 404
    public const string NotFound = "NOT_FOUND";
    public const string BranchNotFound = "BRANCH_NOT_FOUND";
    public const string ProgramNotFound = "PROGRAM_NOT_FOUND";
    public const string CourseNotFound = "COURSE_NOT_FOUND";
    public const string StudentNotFound = "STUDENT_NOT_FOUND";
    public const string PaymentNotFound = "PAYMENT_NOT_FOUND";
    public const string CashierNotFound = "CASHIER_NOT_FOUND";

    // 409
    public const string Conflict = "CONFLICT";
    public const string ConcurrentUpdate = "CONCURRENT_UPDATE";
    public const string BranchNameTaken = "BRANCH_NAME_TAKEN";
    public const string BranchCodeTaken = "BRANCH_CODE_TAKEN";
    public const string ProgramNameTaken = "PROGRAM_NAME_TAKEN";
    public const string PaymentAlreadyReversed = "PAYMENT_ALREADY_REVERSED";
    public const string TransactionIdUsed = "TRANSACTION_ID_USED";
    public const string CashierNameTaken = "CASHIER_NAME_TAKEN";

    // 422
    public const string BusinessRuleViolated = "BUSINESS_RULE_VIOLATED";
    public const string ReferenceNotFound = "REFERENCE_NOT_FOUND";
    public const string CourseNotInProgram = "COURSE_NOT_IN_PROGRAM";
    public const string AmountExceedsDue = "AMOUNT_EXCEEDS_DUE";
    public const string CashierNotAtBranch = "CASHIER_NOT_AT_BRANCH";
    public const string ReceivedAtTooOld = "RECEIVED_AT_TOO_OLD";
    public const string IdempotencyKeyReused = "IDEMPOTENCY_KEY_REUSED";
    public const string ReceiptSeriesExhausted = "RECEIPT_SERIES_EXHAUSTED";
    public const string RegistrationSeriesExhausted = "REGISTRATION_SERIES_EXHAUSTED";

    // Warnings (returned with a success response, never as an error)
    public const string DuplicateMobileInProgram = "DUPLICATE_MOBILE_IN_PROGRAM";

    // 500
    public const string InternalError = "INTERNAL_ERROR";
}
