using FinanceApp.Application.Abstractions;
using FinanceApp.Application.Common;
using FinanceApp.Application.Dtos.Auth;
using FinanceApp.Domain.Common;
using FinanceApp.Domain.Entities;
using FinanceApp.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace FinanceApp.Application.Services;

/// <summary>
/// FR-AUTH-1..7 use cases. Every path that touches users first pins the request to a workspace through
/// <see cref="ICurrentUser.SetSession"/>, so the global query filter applies even before a token exists.
/// </summary>
public sealed class AuthService
{
    public const int MinimumPasswordLength = 8;

    private readonly IAppDbContext _db;
    private readonly ICurrentUser _currentUser;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ITokenService _tokenService;
    private readonly IDateTimeProvider _clock;
    private readonly IAuditService _audit;
    private readonly IMessageLocalizer _messages;

    public AuthService(
        IAppDbContext db,
        ICurrentUser currentUser,
        IPasswordHasher passwordHasher,
        ITokenService tokenService,
        IDateTimeProvider clock,
        IAuditService audit,
        IMessageLocalizer messages)
    {
        _db = db;
        _currentUser = currentUser;
        _passwordHasher = passwordHasher;
        _tokenService = tokenService;
        _clock = clock;
        _audit = audit;
        _messages = messages;
    }

    /// <summary>API-1 / FR-AUTH-1: creates the workspace together with its Host account.</summary>
    public async Task<AuthResultDto> CreateWorkspaceAsync(CreateWorkspaceRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var workspaceName = Required(request.WorkspaceName, "workspaceName");
        var fullName = Required(request.FullName, "fullName");
        var email = User.NormalizeEmail(Required(request.Email, "email"));
        var password = ValidatePassword(request.Password);
        var language = _currentUser.Language;

        var code = await ResolveWorkspaceCodeAsync(request.WorkspaceCode, workspaceName, cancellationToken);

        var workspace = new Workspace
        {
            Name = workspaceName,
            Code = code,
            CurrencyCode = "EGP",
            CurrencySymbol = "ج.م",
            CreatedAtUtc = _clock.UtcNow,
        };

        var host = new User
        {
            WorkspaceId = workspace.Id,
            FullName = fullName,
            Email = email,
            PasswordHash = _passwordHasher.Hash(password),
            Role = Role.Host,
            Status = UserStatus.Active,
            PreferredLanguage = language,
            ApprovedAtUtc = _clock.UtcNow,
        };

        workspace.HostUserId = host.Id;
        workspace.SetSettings(new WorkspaceSettings { Language = language });

        _db.Workspaces.Add(workspace);
        _db.Users.Add(host);

        _currentUser.SetSession(workspace.Id, host.Id, Role.Host, language);

        var tokens = IssueTokens(host);
        _audit.Write(AuditActions.UserCreated, nameof(User), host.Id, new { email, role = Role.Host.ToString(), workspaceCode = code });
        await _db.SaveChangesAsync(cancellationToken);

        return tokens.ToResult(host, code);
    }

    /// <summary>API-2 / FR-AUTH-2: workspace code + email + password, with localized status errors.</summary>
    public async Task<AuthResultDto> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var code = Workspace.NormalizeCode(Required(request.WorkspaceCode, "workspaceCode"));
        var email = User.NormalizeEmail(Required(request.Email, "email"));
        var password = Required(request.Password, "password");
        var now = _clock.UtcNow;

        var workspace = await _db.Workspaces.FirstOrDefaultAsync(w => w.Code == code, cancellationToken)
                        ?? throw new UnauthorizedAppException(ErrorCodes.InvalidCredentials, "Invalid credentials.");

        _currentUser.SetSession(workspace.Id, null, Role.Staff, _currentUser.Language);

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == email, cancellationToken)
                   ?? throw new UnauthorizedAppException(ErrorCodes.InvalidCredentials, "Invalid credentials.");

        // FR-AUTH-2: distinct, localized messages per account state.
        switch (user.Status)
        {
            case UserStatus.Pending:
                throw new ForbiddenAppException("Waiting for admin approval.", ErrorCodes.UserPending);
            case UserStatus.Rejected:
                throw new ForbiddenAppException("Access request rejected.", ErrorCodes.UserRejected);
            case UserStatus.Disabled:
                throw new ForbiddenAppException("Account disabled.", ErrorCodes.UserDisabled);
        }

        // FR-AUTH-6: locked after 5 failed attempts for 10 minutes.
        if (user.IsLockedOut(now))
        {
            var remaining = Math.Max(1, (int)Math.Ceiling((user.LockoutEndUtc!.Value - now).TotalMinutes));
            throw new ForbiddenAppException("Account locked.", ErrorCodes.AccountLocked, new { minutes = remaining });
        }

        if (!_passwordHasher.Verify(user.PasswordHash, password))
        {
            user.RegisterFailedLogin(now);
            _audit.Write(AuditActions.LoginFailed, nameof(User), user.Id, new { email });
            await _db.SaveChangesAsync(cancellationToken);
            throw new UnauthorizedAppException(ErrorCodes.InvalidCredentials, "Invalid credentials.");
        }

        user.RegisterSuccessfulLogin();
        _currentUser.SetSession(workspace.Id, user.Id, user.Role, user.PreferredLanguage);

        var tokens = IssueTokens(user);
        _audit.Write(AuditActions.Login, nameof(User), user.Id, null);
        await _db.SaveChangesAsync(cancellationToken);

        return tokens.ToResult(user, workspace.Code);
    }

    /// <summary>API-3 / FR-AUTH-3: creates a Pending account that cannot sign in until approved.</summary>
    public async Task<RequestAccessResultDto> RequestAccessAsync(
        RequestAccessRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var code = Workspace.NormalizeCode(Required(request.WorkspaceCode, "workspaceCode"));
        var fullName = Required(request.FullName, "fullName");
        var email = User.NormalizeEmail(Required(request.Email, "email"));
        var password = ValidatePassword(request.Password);

        var workspace = await _db.Workspaces.FirstOrDefaultAsync(w => w.Code == code, cancellationToken)
                        ?? throw new NotFoundAppException("No workspace matches this code.", ErrorCodes.WorkspaceNotFound);

        _currentUser.SetSession(workspace.Id, null, Role.Staff, _currentUser.Language);

        var exists = await _db.Users.AnyAsync(u => u.Email == email, cancellationToken);
        if (exists)
        {
            throw new ConflictAppException(
                ErrorCodes.EmailAlreadyUsed,
                "This email is already registered in the workspace.",
                new { field = "email" });
        }

        var user = new User
        {
            WorkspaceId = workspace.Id,
            FullName = fullName,
            Email = email,
            PasswordHash = _passwordHasher.Hash(password),
            Role = Role.Staff,
            Status = UserStatus.Pending,
            PreferredLanguage = _currentUser.Language,
        };

        _db.Users.Add(user);
        _audit.Write(AuditActions.AccessRequested, nameof(User), user.Id, new { email });
        await _db.SaveChangesAsync(cancellationToken);

        return new RequestAccessResultDto(user.Id, UserStatus.Pending, workspace.Name);
    }

    /// <summary>API-4: rotates the refresh token and issues a fresh access token.</summary>
    public async Task<AuthResultDto> RefreshAsync(RefreshRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var raw = Required(request.RefreshToken, "refreshToken");
        var hash = _tokenService.HashRefreshToken(raw);
        var now = _clock.UtcNow;

        var stored = await _db.RefreshTokens
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);

        if (stored is null || !stored.IsActive(now))
        {
            throw new UnauthorizedAppException(ErrorCodes.InvalidToken, "The session has expired.");
        }

        var user = await _db.Users
                       .IgnoreQueryFilters()
                       .FirstOrDefaultAsync(u => u.Id == stored.UserId, cancellationToken)
                   ?? throw new UnauthorizedAppException(ErrorCodes.InvalidToken, "The session has expired.");

        if (user.Status != UserStatus.Active)
        {
            throw new ForbiddenAppException("Account is not active.", ErrorCodes.UserDisabled);
        }

        _currentUser.SetSession(user.WorkspaceId, user.Id, user.Role, user.PreferredLanguage);

        var workspaceCode = await _db.Workspaces
            .Where(w => w.Id == user.WorkspaceId)
            .Select(w => w.Code)
            .FirstOrDefaultAsync(cancellationToken) ?? string.Empty;

        stored.Revoke(now);
        var tokens = IssueTokens(user);
        await _db.SaveChangesAsync(cancellationToken);

        return tokens.ToResult(user, workspaceCode);
    }

    /// <summary>API-5 / FR-AUTH-6: logout revokes the refresh token, so the session cannot be renewed.</summary>
    public async Task LogoutAsync(LogoutRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            return;
        }

        var hash = _tokenService.HashRefreshToken(request.RefreshToken);
        var now = _clock.UtcNow;

        var stored = await _db.RefreshTokens
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);

        if (stored is null || stored.RevokedAtUtc is not null)
        {
            return;
        }

        stored.Revoke(now);
        _audit.Write(AuditActions.Logout, nameof(RefreshToken), stored.Id, null);
        await _db.SaveChangesAsync(cancellationToken);
    }

    private (AccessToken Access, string RefreshToken) IssueTokens(User user)
    {
        var access = _tokenService.CreateAccessToken(user);
        var (rawRefresh, refreshHash) = _tokenService.CreateRefreshToken();

        _db.RefreshTokens.Add(new RefreshToken
        {
            WorkspaceId = user.WorkspaceId,
            UserId = user.Id,
            TokenHash = refreshHash,
            ExpiresAtUtc = _clock.UtcNow.Add(_tokenService.RefreshTokenLifetime),
        });

        return (access, rawRefresh);
    }

    /// <summary>FR-AUTH-1: the code is generated from the workspace name unless the caller supplies one.</summary>
    private async Task<string> ResolveWorkspaceCodeAsync(string? requested, string workspaceName, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(requested))
        {
            var candidate = Workspace.NormalizeCode(requested);
            if (candidate.Length is < 3 or > 32)
            {
                throw new ValidationAppException(new Dictionary<string, string[]>
                {
                    ["workspaceCode"] = [_messages.Get("FIELD_LENGTH", _currentUser.Language, 3, 32)],
                });
            }

            if (await _db.Workspaces.AnyAsync(w => w.Code == candidate, cancellationToken))
            {
                throw new ConflictAppException(ErrorCodes.WorkspaceCodeTaken, "This workspace code is already used.");
            }

            return candidate;
        }

        var letters = new string(workspaceName
            .Where(c => char.IsAsciiLetterOrDigit(c))
            .Select(char.ToUpperInvariant)
            .ToArray());

        var baseCode = letters.Length >= 3 ? letters[..Math.Min(10, letters.Length)] : "WS";
        var candidateCode = baseCode;
        var suffix = 0;

        while (await _db.Workspaces.AnyAsync(w => w.Code == candidateCode, cancellationToken))
        {
            suffix++;
            candidateCode = baseCode + suffix.ToString("00", System.Globalization.CultureInfo.InvariantCulture);
        }

        return candidateCode;
    }

    private string ValidatePassword(string? password)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length < MinimumPasswordLength)
        {
            throw new ValidationAppException(new Dictionary<string, string[]>
            {
                ["password"] = [_messages.Get("PASSWORD_TOO_SHORT", _currentUser.Language, MinimumPasswordLength)],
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
}

internal static class AuthResultExtensions
{
    public static AuthResultDto ToResult(this (AccessToken Access, string RefreshToken) tokens, User user, string workspaceCode) =>
        new(
            tokens.Access.Value,
            tokens.RefreshToken,
            tokens.Access.ExpiresAtUtc,
            workspaceCode,
            UserAdminService.ToDto(user));
}
