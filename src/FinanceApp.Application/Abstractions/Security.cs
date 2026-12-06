using FinanceApp.Domain.Entities;
using FinanceApp.Domain.Enums;

namespace FinanceApp.Application.Abstractions;

public sealed record AccessToken(string Value, DateTime ExpiresAtUtc);

public interface IPasswordHasher
{
    /// <summary>PBKDF2 hash with a per-password salt, stored in a self-describing format.</summary>
    string Hash(string password);

    bool Verify(string passwordHash, string password);
}

public interface ITokenService
{
    /// <summary>Lifetime of a refresh token (7 days by default, Section 2.1).</summary>
    TimeSpan RefreshTokenLifetime { get; }

    AccessToken CreateAccessToken(User user);

    /// <summary>Creates an opaque refresh token and the SHA-256 hash that is persisted (never the raw value).</summary>
    (string RawToken, string TokenHash) CreateRefreshToken();

    string HashRefreshToken(string rawToken);
}

/// <summary>BR-11: everything is stored in UTC and displayed in local time.</summary>
public interface IDateTimeProvider
{
    DateTime UtcNow { get; }

    /// <summary>Today in the workspace's local time zone; used by BR-8 and the dashboard.</summary>
    DateOnly TodayLocal { get; }
}

/// <summary>Resolves localized API messages by stable error code (Section 9.1).</summary>
public interface IMessageLocalizer
{
    string Get(string code, string? language);

    string Get(string code, string? language, params object?[] arguments);
}

/// <summary>Permission checks from Section 3, kept in one place so controllers and services agree.</summary>
public static class PermissionRules
{
    public static bool CanManageUsers(Role role) => role is Role.Host or Role.Admin;

    public static bool CanEditPrices(Role role) => role is Role.Host or Role.Admin;

    /// <summary>FR-STK-1: Staff may create items but not change their prices.</summary>
    /// <summary>Only the manager (Host or Admin) adds or edits items and receives stock.</summary>
    public static bool CanManageStock(Role role) => role is Role.Host or Role.Admin;

    /// <summary>Cashiers sell at the sale price and never see purchase (cost) prices.</summary>
    public static bool CanSeeCost(Role role) => role is not Role.Cashier;

    /// <summary>Cashier sales always name a customer (by mobile number).</summary>
    public static bool MustNameCustomer(Role role) => role is Role.Cashier;

    public static bool CanVoidTransactions(Role role) => role is Role.Host or Role.Admin;

    public static bool CanViewReports(Role role) => role is Role.Host or Role.Admin;

    public static bool CanManageSettings(Role role) => role is Role.Host or Role.Admin;

    /// <summary>FR-OUT-2: Staff price override is additionally gated by the workspace setting.</summary>
    public static bool CanOverridePrice(Role role, bool allowStaffPriceOverride) =>
        role is Role.Host or Role.Admin || allowStaffPriceOverride;
}
