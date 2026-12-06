using FinanceApp.Domain.Common;
using FinanceApp.Domain.Enums;

namespace FinanceApp.Domain.Entities;

/// <summary>FR-AUTH-1..6. Email is unique per workspace; the first user of a workspace is its Host.</summary>
public sealed class User : WorkspaceEntity
{
    /// <summary>FR-AUTH-6: lock after 5 failed attempts for 10 minutes.</summary>
    public const int MaxFailedLoginAttempts = 5;

    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(10);

    public string FullName { get; set; } = string.Empty;

    /// <summary>Stored lower-cased; uniqueness is enforced per workspace.</summary>
    public string Email { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;

    public Role Role { get; set; } = Role.Staff;

    public UserStatus Status { get; set; } = UserStatus.Pending;

    public string? RejectionReason { get; set; }

    public int FailedLoginCount { get; set; }

    public DateTime? LockoutEndUtc { get; set; }

    /// <summary>"en" or "ar" (Section 9.1).</summary>
    public string PreferredLanguage { get; set; } = "en";

    public Guid? ApprovedBy { get; set; }

    public DateTime? ApprovedAtUtc { get; set; }

    public bool IsLockedOut(DateTime nowUtc) => LockoutEndUtc is { } end && end > nowUtc;

    public void RegisterFailedLogin(DateTime nowUtc)
    {
        FailedLoginCount++;
        if (FailedLoginCount >= MaxFailedLoginAttempts)
        {
            LockoutEndUtc = nowUtc.Add(LockoutDuration);
            FailedLoginCount = 0;
        }
    }

    public void RegisterSuccessfulLogin()
    {
        FailedLoginCount = 0;
        LockoutEndUtc = null;
    }

    /// <summary>FR-AUTH-4: approval makes the account Active with the role chosen by the approver.</summary>
    public void Approve(Role role, Guid approvedBy, DateTime nowUtc)
    {
        Role = role;
        Status = UserStatus.Active;
        RejectionReason = null;
        ApprovedBy = approvedBy;
        ApprovedAtUtc = nowUtc;
        RegisterSuccessfulLogin();
    }

    /// <summary>FR-AUTH-4: rejection may carry a reason shown on the login screen.</summary>
    public void Reject(string? reason)
    {
        Status = UserStatus.Rejected;
        RejectionReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        ApprovedBy = null;
        ApprovedAtUtc = null;
    }

    /// <summary>FR-AUTH-5: the Host can never be disabled.</summary>
    public void Disable()
    {
        if (Role == Role.Host)
        {
            throw new DomainRuleException(ErrorCodes.HostCannotBeDisabled, "The workspace host cannot be disabled.");
        }

        Status = UserStatus.Disabled;
    }

    public void Enable()
    {
        if (Status == UserStatus.Disabled)
        {
            Status = UserStatus.Active;
        }
    }

    public void ChangeRole(Role role)
    {
        if (Role == Role.Host)
        {
            throw new DomainRuleException(ErrorCodes.HostCannotBeDisabled, "The workspace host keeps the host role.");
        }

        Role = role;
    }

    public void SetPasswordHash(string passwordHash) => PasswordHash = passwordHash;

    /// <summary>BR-... e-mail is compared case-insensitively and stored lower-cased.</summary>
    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();
}

/// <summary>Refresh token stored hashed; 7-day lifetime, rotated on every use.</summary>
public sealed class RefreshToken : WorkspaceEntity
{
    public Guid UserId { get; set; }

    /// <summary>SHA-256 hash of the opaque token value. The raw token is never stored (Section 11: never log tokens).</summary>
    public string TokenHash { get; set; } = string.Empty;

    public DateTime ExpiresAtUtc { get; set; }

    public DateTime? RevokedAtUtc { get; set; }

    public bool IsActive(DateTime nowUtc) => RevokedAtUtc is null && ExpiresAtUtc > nowUtc;

    public void Revoke(DateTime nowUtc) => RevokedAtUtc = nowUtc;
}
