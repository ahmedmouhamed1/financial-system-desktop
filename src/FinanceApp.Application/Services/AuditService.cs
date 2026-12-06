using FinanceApp.Application.Abstractions;

namespace FinanceApp.Application.Services;

/// <summary>FR-AUD: one call per audited action, persisted with the surrounding unit of work.</summary>
public interface IAuditService
{
    void Write(string action, string entityType, Guid? entityId = null, object? details = null);
}

/// <summary>Well-known audit action names (FR-AUD).</summary>
public static class AuditActions
{
    public const string Login = "Login";
    public const string LoginFailed = "LoginFailed";
    public const string Logout = "Logout";
    public const string AccessRequested = "AccessRequested";
    public const string WorkspaceCreated = "WorkspaceCreated";
    public const string UserApproved = "UserApproved";
    public const string UserRejected = "UserRejected";
    public const string UserCreated = "UserCreated";
    public const string UserUpdated = "UserUpdated";
    public const string PasswordReset = "PasswordReset";
    public const string PriceChange = "PriceChange";
    public const string StockIn = "StockIn";
    public const string Sale = "Sale";
    public const string Payment = "Payment";
    public const string Void = "Void";
    public const string Adjustment = "Adjustment";
    public const string SettingsChange = "SettingsChange";

    // Till activity for the managers' cashier log.
    public const string CustomerCreated = "CustomerCreated";
    public const string SaleHeld = "SaleHeld";
    public const string SaleResumed = "SaleResumed";
    public const string SaleCleared = "SaleCleared";
    public const string DrawerOpened = "DrawerOpened";
    public const string ReceiptReprinted = "ReceiptReprinted";
    public const string ShiftOpened = "ShiftOpened";
    public const string ShiftClosed = "ShiftClosed";

    /// <summary>Events the desktop till reports itself (they happen only on the screen, not in the API).</summary>
    public static readonly IReadOnlySet<string> TillEvents =
        new HashSet<string>(StringComparer.Ordinal) { SaleHeld, SaleResumed, SaleCleared, DrawerOpened, ReceiptReprinted };
}

public sealed class AuditService : IAuditService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUser _currentUser;
    private readonly IDateTimeProvider _clock;

    public AuditService(IAppDbContext db, ICurrentUser currentUser, IDateTimeProvider clock)
    {
        _db = db;
        _currentUser = currentUser;
        _clock = clock;
    }

    public void Write(string action, string entityType, Guid? entityId = null, object? details = null)
    {
        _db.AuditLogs.Add(new Domain.Entities.AuditLog
        {
            WorkspaceId = _currentUser.WorkspaceId ?? Guid.Empty,
            UserId = _currentUser.UserId,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            DetailsJson = details is null ? null : System.Text.Json.JsonSerializer.Serialize(details),
            CreatedAtUtc = _clock.UtcNow,
        });
    }
}
