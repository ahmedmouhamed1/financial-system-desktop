using FinanceApp.Application.Dtos.Auth;
using FinanceApp.Application.Dtos.Users;
using FinanceApp.Application.Services;
using FinanceApp.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinanceApp.Api.Controllers;

/// <summary>Section 8.2: API-6..11. Only Host and Admin may manage members (Section 3).</summary>
[ApiController]
[Route("api/v1/users")]
[Authorize(Roles = "Host,Admin")]
public sealed class UsersController : ControllerBase
{
    private readonly UserAdminService _users;

    public UsersController(UserAdminService users) => _users = users;

    /// <summary>API-6: list members, optionally by status (for example Pending for approvals).</summary>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<UserDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<UserDto>>> GetUsers(
        [FromQuery] UserStatus? status,
        CancellationToken cancellationToken) =>
        Ok(await _users.GetUsersAsync(status, cancellationToken));

    /// <summary>API-7: approve a pending request with the role it will get.</summary>
    [HttpPost("{id:guid}/approve")]
    [ProducesResponseType(typeof(UserDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<UserDto>> Approve(
        Guid id,
        [FromBody] ApproveUserRequest request,
        CancellationToken cancellationToken) =>
        Ok(await _users.ApproveAsync(id, request, cancellationToken));

    /// <summary>API-8: reject a pending request.</summary>
    [HttpPost("{id:guid}/reject")]
    [ProducesResponseType(typeof(UserDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<UserDto>> Reject(
        Guid id,
        [FromBody] RejectUserRequest request,
        CancellationToken cancellationToken) =>
        Ok(await _users.RejectAsync(id, request, cancellationToken));

    /// <summary>API-9: create an active member directly.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(UserDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] CreateUserRequest request, CancellationToken cancellationToken)
    {
        var user = await _users.CreateAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, user);
    }

    /// <summary>API-10: change role and/or enable-disable.</summary>
    [HttpPatch("{id:guid}")]
    [ProducesResponseType(typeof(UserDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<UserDto>> Update(
        Guid id,
        [FromBody] UpdateUserRequest request,
        CancellationToken cancellationToken) =>
        Ok(await _users.UpdateAsync(id, request, cancellationToken));

    /// <summary>API-11: set a new password.</summary>
    [HttpPost("{id:guid}/reset-password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ResetPassword(
        Guid id,
        [FromBody] ResetPasswordRequest request,
        CancellationToken cancellationToken)
    {
        await _users.ResetPasswordAsync(id, request, cancellationToken);
        return NoContent();
    }
}
