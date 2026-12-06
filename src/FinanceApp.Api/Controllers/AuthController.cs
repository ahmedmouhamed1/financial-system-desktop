using FinanceApp.Application.Dtos.Auth;
using FinanceApp.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace FinanceApp.Api.Controllers;

/// <summary>Section 8.1: API-1..5. Anonymous except logout.</summary>
[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly AuthService _authService;

    public AuthController(AuthService authService) => _authService = authService;

    /// <summary>API-1: create a workspace and its Host account.</summary>
    [AllowAnonymous]
    [HttpPost("workspaces")]
    [ProducesResponseType(typeof(AuthResultDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateWorkspace(
        [FromBody] CreateWorkspaceRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _authService.CreateWorkspaceAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    /// <summary>API-2: workspace code + email + password.</summary>
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    [HttpPost("login")]
    [ProducesResponseType(typeof(AuthResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<AuthResultDto>> Login(
        [FromBody] LoginRequest request,
        CancellationToken cancellationToken) =>
        Ok(await _authService.LoginAsync(request, cancellationToken));

    /// <summary>API-3: request access; the account stays Pending until an Admin approves it.</summary>
    [AllowAnonymous]
    [HttpPost("request-access")]
    [ProducesResponseType(typeof(RequestAccessResultDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> RequestAccess(
        [FromBody] RequestAccessRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _authService.RequestAccessAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    /// <summary>API-4: exchange a refresh token for a new pair.</summary>
    [AllowAnonymous]
    [HttpPost("refresh")]
    [ProducesResponseType(typeof(AuthResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<AuthResultDto>> Refresh(
        [FromBody] RefreshRequest request,
        CancellationToken cancellationToken) =>
        Ok(await _authService.RefreshAsync(request, cancellationToken));

    /// <summary>API-5: revoke the refresh token (FR-AUTH-6).</summary>
    [Authorize]
    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout([FromBody] LogoutRequest request, CancellationToken cancellationToken)
    {
        await _authService.LogoutAsync(request, cancellationToken);
        return NoContent();
    }
}
