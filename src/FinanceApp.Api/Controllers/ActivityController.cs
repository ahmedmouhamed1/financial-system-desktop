using FinanceApp.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinanceApp.Api.Controllers;

/// <summary>The till reports screen-only events (hold, resume, clear, drawer, reprint) for the cashier log.</summary>
[ApiController]
[Route("api/v1/activity")]
[Authorize]
public sealed class ActivityController : ControllerBase
{
    private readonly TillActivityService _activity;

    public ActivityController(TillActivityService activity) => _activity = activity;

    [HttpPost]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Record([FromBody] TillActivityRequest request, CancellationToken cancellationToken)
    {
        await _activity.RecordAsync(request.Action, request.Details, cancellationToken);
        return NoContent();
    }
}

public sealed record TillActivityRequest(string Action, string? Details);
