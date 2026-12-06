namespace FinanceApp.Domain.Common;

/// <summary>
/// Raised when a business rule (BR-x) is violated. The API maps it to HTTP 422 with the stable error code
/// required by Section 8, so clients can react without parsing text.
/// </summary>
public sealed class DomainRuleException : Exception
{
    public DomainRuleException(string code, string fallbackMessage, object? details = null)
        : base(fallbackMessage)
    {
        Code = code;
        Details = details;
    }

    /// <summary>Stable, language-neutral error code returned to clients (for example STOCK_INSUFFICIENT).</summary>
    public string Code { get; }

    /// <summary>Optional structured context, for example the item code and the available quantity.</summary>
    public object? Details { get; }
}

/// <summary>Stable error codes shared by the API, the localization catalogue and the Flutter client.</summary>
public static class ErrorCodes
{
    public const string ValidationFailed = "VALIDATION_FAILED";
    public const string InvalidCredentials = "INVALID_CREDENTIALS";
    public const string UserPending = "USER_PENDING_APPROVAL";
    public const string UserRejected = "USER_REJECTED";
    public const string UserDisabled = "USER_DISABLED";
    public const string AccountLocked = "ACCOUNT_LOCKED";
    public const string EmailAlreadyUsed = "EMAIL_ALREADY_USED";
    public const string WorkspaceCodeTaken = "WORKSPACE_CODE_TAKEN";
    public const string WorkspaceNotFound = "WORKSPACE_NOT_FOUND";
    public const string UserNotPending = "USER_NOT_PENDING";
    public const string InvalidToken = "INVALID_TOKEN";
    public const string WeakPassword = "WEAK_PASSWORD";
    public const string NotFound = "NOT_FOUND";
    public const string Forbidden = "FORBIDDEN";
    public const string Unauthorized = "UNAUTHORIZED";
    public const string StockInsufficient = "STOCK_INSUFFICIENT";
    public const string StockCodeDuplicate = "STOCK_CODE_DUPLICATE";
    public const string StockBarcodeDuplicate = "STOCK_BARCODE_DUPLICATE";
    public const string BarcodeNotFound = "BARCODE_NOT_FOUND";
    public const string WalkInMustPayInFull = "WALK_IN_MUST_PAY_IN_FULL";
    public const string CustomerRequired = "CUSTOMER_REQUIRED";
    public const string ShiftNotOpen = "SHIFT_NOT_OPEN";
    public const string ClientPhoneDuplicate = "CLIENT_PHONE_DUPLICATE";
    public const string DiscountExceedsSubtotal = "DISCOUNT_EXCEEDS_SUBTOTAL";
    public const string DocumentAlreadyVoided = "DOCUMENT_ALREADY_VOIDED";
    public const string ConcurrencyConflict = "CONCURRENCY_CONFLICT";
    public const string HostCannotBeDisabled = "HOST_CANNOT_BE_DISABLED";
    public const string InvalidReference = "INVALID_REFERENCE";
    public const string ExportFormatUnsupported = "EXPORT_FORMAT_UNSUPPORTED";
    public const string Unexpected = "UNEXPECTED_ERROR";
}
