using System.Security.Claims;
using FinanceApp.Application.Abstractions;
using FinanceApp.Domain.Enums;
using Microsoft.AspNetCore.Http;

namespace FinanceApp.Infrastructure.Security;

/// <summary>JWT claim names used by the access token.</summary>
public static class AppClaimTypes
{
    public const string UserId = "sub";
    public const string WorkspaceId = "wid";
    public const string Role = "role";
    public const string FullName = "name";
    public const string Email = "email";
}

/// <summary>
/// Request-scoped identity. Reads the validated JWT for ordinary requests and can be pointed at a
/// workspace explicitly during login / request-access, when no token exists yet.
/// </summary>
public sealed class CurrentUser : ICurrentUser
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private bool _resolved;
    private Guid? _userId;
    private Guid? _workspaceId;
    private Role _role = Role.Staff;
    private string _language = "en";

    public CurrentUser(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public Guid? UserId
    {
        get
        {
            Resolve();
            return _userId;
        }
    }

    public Guid? WorkspaceId
    {
        get
        {
            Resolve();
            return _workspaceId;
        }
    }

    public Role Role
    {
        get
        {
            Resolve();
            return _role;
        }
    }

    public string Language
    {
        get
        {
            Resolve();
            return _language;
        }
    }

    public bool IsAuthenticated => UserId is not null && WorkspaceId is not null;

    public bool IsInRole(params Role[] roles) => roles.Contains(Role);

    /// <summary>Used by the auth use cases before any token exists.</summary>
    public void SetSession(Guid workspaceId, Guid? userId, Role role, string? language = null)
    {
        _workspaceId = workspaceId;
        _userId = userId;
        _role = role;
        if (!string.IsNullOrWhiteSpace(language))
        {
            _language = NormalizeLanguage(language);
        }

        _resolved = true;
    }

    private void Resolve()
    {
        if (_resolved)
        {
            return;
        }

        _resolved = true;

        var context = _httpContextAccessor.HttpContext;
        if (context is null)
        {
            return;
        }

        _language = ResolveLanguage(context);

        var principal = context.User;
        if (principal?.Identity?.IsAuthenticated != true)
        {
            return;
        }

        if (Guid.TryParse(principal.FindFirst(AppClaimTypes.UserId)?.Value, out var userId))
        {
            _userId = userId;
        }

        if (Guid.TryParse(principal.FindFirst(AppClaimTypes.WorkspaceId)?.Value, out var workspaceId))
        {
            _workspaceId = workspaceId;
        }

        if (Enum.TryParse<Role>(principal.FindFirst(AppClaimTypes.Role)?.Value, ignoreCase: true, out var role))
        {
            _role = role;
        }
    }

    /// <summary>Section 8: the Accept-Language header selects the API message language.</summary>
    public static string ResolveLanguage(HttpContext context)
    {
        var header = context.Request.Headers.AcceptLanguage.ToString();
        if (string.IsNullOrWhiteSpace(header))
        {
            return "en";
        }

        foreach (var candidate in header.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var tag = candidate.Split(';')[0].Trim();
            if (tag.StartsWith("ar", StringComparison.OrdinalIgnoreCase))
            {
                return "ar";
            }

            if (tag.StartsWith("en", StringComparison.OrdinalIgnoreCase))
            {
                return "en";
            }
        }

        return "en";
    }

    public static string NormalizeLanguage(string? language) =>
        string.Equals(language?.Trim(), "ar", StringComparison.OrdinalIgnoreCase) ? "ar" : "en";
}
