using FinanceApp.Application.Abstractions;
using FinanceApp.Application.Common;
using FinanceApp.Application.Dtos.Auth;
using FinanceApp.Application.Dtos.Users;
using FinanceApp.Domain.Common;
using FinanceApp.Domain.Entities;
using FinanceApp.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace FinanceApp.Application.Services;

/// <summary>FR-AUTH-4 / FR-AUTH-5: members, approvals, roles and password resets (API-6..11).</summary>
public sealed class UserAdminService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUser _currentUser;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IDateTimeProvider _clock;
    private readonly IAuditService _audit;
    private readonly IMessageLocalizer _messages;

    public UserAdminService(
        IAppDbContext db,
        ICurrentUser currentUser,
        IPasswordHasher passwordHasher,
        IDateTimeProvider clock,
        IAuditService audit,
        IMessageLocalizer messages)
    {
        _db = db;
        _currentUser = currentUser;
        _passwordHasher = passwordHasher;
        _clock = clock;
        _audit = audit;
        _messages = messages;
    }

    /// <summary>API-6: the members list, optionally filtered by status.</summary>
    public async Task<IReadOnlyList<UserDto>> GetUsersAsync(UserStatus? status, CancellationToken cancellationToken = default)
    {
        EnsureManager();

        var query = _db.Users.AsNoTracking();
        if (status is not null)
        {
            query = query.Where(u => u.Status == status);
        }

        return await query
            .OrderBy(u => u.Status)
            .ThenBy(u => u.FullName)
            .Select(u => new UserDto(
                u.Id,
                u.FullName,
                u.Email,
                u.Role,
                u.Status,
                u.PreferredLanguage,
                u.RejectionReason,
                u.ApprovedAtUtc,
                u.CreatedAtUtc))
            .ToListAsync(cancellationToken);
    }

    /// <summary>API-7 / FR-AUTH-4: approve a pending request and choose its role.</summary>
    public async Task<UserDto> ApproveAsync(Guid userId, ApproveUserRequest request, CancellationToken cancellationToken = default)
    {
        EnsureManager();
        ArgumentNullException.ThrowIfNull(request);
        ValidateAssignableRole(request.Role);

        var user = await FindAsync(userId, cancellationToken);

        if (user.Status is not (UserStatus.Pending or UserStatus.Rejected))
        {
            throw new ConflictAppException(
                ErrorCodes.UserNotPending,
                _messages.Get(ErrorCodes.UserNotPending, _currentUser.Language));
        }

        user.Approve(request.Role, _currentUser.UserId ?? Guid.Empty, _clock.UtcNow);
        _audit.Write(AuditActions.UserApproved, nameof(User), user.Id, new { role = request.Role.ToString() });
        await _db.SaveChangesAsync(cancellationToken);

        return ToDto(user);
    }

    /// <summary>API-8: reject a request, optionally with a reason.</summary>
    public async Task<UserDto> RejectAsync(Guid userId, RejectUserRequest request, CancellationToken cancellationToken = default)
    {
        EnsureManager();
        ArgumentNullException.ThrowIfNull(request);

        var user = await FindAsync(userId, cancellationToken);

        if (user.Role == Role.Host)
        {
            throw new ForbiddenAppException("The workspace host cannot be rejected.");
        }

        user.Reject(request.Reason);
        _audit.Write(AuditActions.UserRejected, nameof(User), user.Id, new { reason = user.RejectionReason });
        await _db.SaveChangesAsync(cancellationToken);

        return ToDto(user);
    }

    /// <summary>API-9: create an already-active member.</summary>
    public async Task<UserDto> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken = default)
    {
        EnsureManager();
        ArgumentNullException.ThrowIfNull(request);
        ValidateAssignableRole(request.Role);

        var fullName = Required(request.FullName, "fullName");
        var email = User.NormalizeEmail(Required(request.Email, "email"));
        var password = ValidatePassword(request.Password);

        if (await _db.Users.AnyAsync(u => u.Email == email, cancellationToken))
        {
            throw new ConflictAppException(
                ErrorCodes.EmailAlreadyUsed,
                _messages.Get(ErrorCodes.EmailAlreadyUsed, _currentUser.Language),
                new { field = "email" });
        }

        var user = new User
        {
            WorkspaceId = _currentUser.WorkspaceId ?? Guid.Empty,
            FullName = fullName,
            Email = email,
            PasswordHash = _passwordHasher.Hash(password),
            Role = request.Role,
            Status = UserStatus.Active,
            PreferredLanguage = _currentUser.Language,
            ApprovedBy = _currentUser.UserId,
            ApprovedAtUtc = _clock.UtcNow,
        };

        _db.Users.Add(user);
        _audit.Write(AuditActions.UserCreated, nameof(User), user.Id, new { email, role = request.Role.ToString() });
        await _db.SaveChangesAsync(cancellationToken);

        return ToDto(user);
    }

    /// <summary>API-10: change role and/or enable-disable. The Host can never be disabled.</summary>
    public async Task<UserDto> UpdateAsync(Guid userId, UpdateUserRequest request, CancellationToken cancellationToken = default)
    {
        EnsureManager();
        ArgumentNullException.ThrowIfNull(request);

        var user = await FindAsync(userId, cancellationToken);

        if (request.Role is { } role)
        {
            ValidateAssignableRole(role);
            user.ChangeRole(role);
        }

        if (request.IsActive is { } isActive)
        {
            if (isActive)
            {
                user.Enable();
            }
            else
            {
                user.Disable();
            }
        }

        _audit.Write(AuditActions.UserUpdated, nameof(User), user.Id, new { role = user.Role.ToString(), status = user.Status.ToString() });
        await _db.SaveChangesAsync(cancellationToken);

        return ToDto(user);
    }

    /// <summary>API-11.</summary>
    public async Task ResetPasswordAsync(Guid userId, ResetPasswordRequest request, CancellationToken cancellationToken = default)
    {
        EnsureManager();
        ArgumentNullException.ThrowIfNull(request);

        var user = await FindAsync(userId, cancellationToken);
        var password = ValidatePassword(request.NewPassword);

        user.SetPasswordHash(_passwordHasher.Hash(password));
        user.RegisterSuccessfulLogin();
        _audit.Write(AuditActions.PasswordReset, nameof(User), user.Id, null);
        await _db.SaveChangesAsync(cancellationToken);
    }

    private async Task<User> FindAsync(Guid userId, CancellationToken cancellationToken) =>
        await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
        ?? throw new NotFoundAppException("The user was not found.");

    private void EnsureManager()
    {
        if (!PermissionRules.CanManageUsers(_currentUser.Role))
        {
            throw new ForbiddenAppException();
        }
    }

    /// <summary>Section 3: exactly one Host per workspace, so it can never be assigned through these endpoints.</summary>
    private void ValidateAssignableRole(Role role)
    {
        if (role == Role.Host)
        {
            throw new ValidationAppException(new Dictionary<string, string[]>
            {
                ["role"] = [_messages.Get("INVALID_ROLE", _currentUser.Language)],
            });
        }
    }

    private string ValidatePassword(string? password)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length < AuthService.MinimumPasswordLength)
        {
            throw new ValidationAppException(new Dictionary<string, string[]>
            {
                ["newPassword"] = [_messages.Get("PASSWORD_TOO_SHORT", _currentUser.Language, AuthService.MinimumPasswordLength)],
            });
        }

        return password;
    }

    private string Required(string? value, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ValidationAppException(new Dictionary<string, string[]>
            {
                [field] = [_messages.Get("FIELD_REQUIRED", _currentUser.Language)],
            });
        }

        return value.Trim();
    }

    public static UserDto ToDto(User user) =>
        new(
            user.Id,
            user.FullName,
            user.Email,
            user.Role,
            user.Status,
            user.PreferredLanguage,
            user.RejectionReason,
            user.ApprovedAtUtc,
            user.CreatedAtUtc);
}
