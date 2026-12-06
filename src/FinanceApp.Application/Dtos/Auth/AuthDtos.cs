using FinanceApp.Domain.Enums;

namespace FinanceApp.Application.Dtos.Auth;

/// <summary>API-1: creates the workspace and its Host (FR-AUTH-1).</summary>
public sealed record CreateWorkspaceRequest(
    string WorkspaceName,
    string FullName,
    string Email,
    string Password,
    string? WorkspaceCode = null);

/// <summary>API-2 / FR-AUTH-2.</summary>
public sealed record LoginRequest(string WorkspaceCode, string Email, string Password);

/// <summary>API-3 / FR-AUTH-3: creates a Pending account that cannot log in yet.</summary>
public sealed record RequestAccessRequest(string WorkspaceCode, string FullName, string Email, string Password);

/// <summary>API-4.</summary>
public sealed record RefreshRequest(string RefreshToken);

/// <summary>API-5.</summary>
public sealed record LogoutRequest(string? RefreshToken);

/// <summary>Returned by API-1, API-2 and API-4.</summary>
public sealed record AuthResultDto(
    string AccessToken,
    string RefreshToken,
    DateTime AccessTokenExpiresAtUtc,
    string WorkspaceCode,
    UserDto User);

/// <summary>User shape shared by the auth and members endpoints.</summary>
public sealed record UserDto(
    Guid Id,
    string FullName,
    string Email,
    Role Role,
    UserStatus Status,
    string PreferredLanguage,
    string? RejectionReason,
    DateTime? ApprovedAtUtc,
    DateTime CreatedAtUtc);

/// <summary>Result of API-3: the account exists but cannot sign in until approved.</summary>
public sealed record RequestAccessResultDto(Guid UserId, UserStatus Status, string WorkspaceName);
