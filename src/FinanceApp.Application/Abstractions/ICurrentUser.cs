using FinanceApp.Domain.Enums;

namespace FinanceApp.Application.Abstractions;

/// <summary>
/// Request-scoped identity. Populated from the JWT on ordinary requests and explicitly by the auth flow
/// while a workspace is being resolved (login cannot be filtered by workspace before it is known).
/// </summary>
public interface ICurrentUser
{
    Guid? UserId { get; }

    Guid? WorkspaceId { get; }

    Role Role { get; }

    /// <summary>Resolved from Accept-Language: "en" or "ar" (Section 8, Section 9.1).</summary>
    string Language { get; }

    bool IsAuthenticated { get; }

    bool IsInRole(params Role[] roles);

    /// <summary>
    /// Points the request at a workspace and user. Used by login / request-access, where the token does not
    /// exist yet but tenant-scoped queries must already be constrained (Section 7 isolation).
    /// </summary>
    void SetSession(Guid workspaceId, Guid? userId, Role role, string? language = null);
}
