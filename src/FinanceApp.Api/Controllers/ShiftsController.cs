using FinanceApp.Application.Dtos.Shifts;
using FinanceApp.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinanceApp.Api.Controllers;

/// <summary>Cashier shifts: open, live income (cash / transfer), close; managers list all shifts.</summary>
[ApiController]
[Route("api/v1/shifts")]
[Authorize]
public sealed class ShiftsController : ControllerBase
{
    private readonly ShiftService _shifts;

    public ShiftsController(ShiftService shifts) => _shifts = shifts;

    /// <summary>The caller's open shift with live totals; 204 when no shift is open.</summary>
    [HttpGet("current")]
    [ProducesResponseType(typeof(ShiftDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Current(CancellationToken cancellationToken) =>
        await _shifts.GetCurrentAsync(cancellationToken) is { } shift ? Ok(shift) : NoContent();

    [HttpPost("open")]
    [ProducesResponseType(typeof(ShiftDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ShiftDto>> Open([FromBody] OpenShiftRequest request, CancellationToken cancellationToken) =>
        Ok(await _shifts.OpenAsync(request, cancellationToken));

    [HttpPost("current/close")]
    [ProducesResponseType(typeof(ShiftDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ShiftDto>> Close([FromBody] CloseShiftRequest request, CancellationToken cancellationToken) =>
        Ok(await _shifts.CloseCurrentAsync(request, cancellationToken));

    [HttpGet]
    [Authorize(Roles = RoleGroups.Management)]
    [ProducesResponseType(typeof(ShiftPage), StatusCodes.Status200OK)]
    public async Task<ActionResult<ShiftPage>> List(
        [FromQuery] Guid? userId,
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        CancellationToken cancellationToken) =>
        Ok(await _shifts.ListAsync(userId, from, to, page, pageSize, cancellationToken));
}
