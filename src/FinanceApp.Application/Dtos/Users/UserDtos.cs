using FinanceApp.Domain.Enums;

namespace FinanceApp.Application.Dtos.Users;

/// <summary>API-7: the approver also chooses the role (FR-AUTH-4).</summary>
public sealed record ApproveUserRequest(Role Role);

/// <summary>API-8: rejection reason is optional.</summary>
public sealed record RejectUserRequest(string? Reason);

/// <summary>API-9: an Admin creates an already-active member.</summary>
public sealed record CreateUserRequest(string FullName, string Email, string Password, Role Role);

/// <summary>API-10: change role and/or enable-disable. Null fields are left untouched.</summary>
public sealed record UpdateUserRequest(Role? Role = null, bool? IsActive = null);

/// <summary>API-11.</summary>
public sealed record ResetPasswordRequest(string NewPassword);
