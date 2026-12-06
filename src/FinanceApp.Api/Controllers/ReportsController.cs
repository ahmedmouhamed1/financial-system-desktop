using FinanceApp.Application.Dtos.Reports;
using FinanceApp.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinanceApp.Api.Controllers;

/// <summary>Section 8.6: API-31..33.</summary>
[ApiController]
[Route("api/v1")]
[Authorize]
public sealed class ReportsController : ControllerBase
{
    private readonly ReportsService _reports;

    public ReportsController(ReportsService reports) => _reports = reports;

    /// <summary>API-31: dashboard cards, the due list and the 30-day sales series.</summary>
    [Authorize(Roles = RoleGroups.BackOffice)]
    [HttpGet("dashboard")]
    [ProducesResponseType(typeof(DashboardDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<DashboardDto>> Dashboard(CancellationToken cancellationToken) =>
        Ok(await _reports.GetDashboardAsync(cancellationToken));

    /// <summary>API-32 read.</summary>
    [HttpGet("settings")]
    [ProducesResponseType(typeof(WorkspaceSettingsDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<WorkspaceSettingsDto>> GetSettings(CancellationToken cancellationToken) =>
        Ok(await _reports.GetSettingsAsync(cancellationToken));

    /// <summary>API-32 write (Admin/Host only).</summary>
    [HttpPut("settings")]
    [ProducesResponseType(typeof(WorkspaceSettingsDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<WorkspaceSettingsDto>> UpdateSettings(
        [FromBody] UpdateSettingsRequest request,
        CancellationToken cancellationToken) =>
        Ok(await _reports.UpdateSettingsAsync(request, cancellationToken));

    /// <summary>API-33: audit trail (Admin/Host only).</summary>
    [Authorize(Roles = RoleGroups.BackOffice)]
    [HttpGet("audit-logs")]
    [ProducesResponseType(typeof(AuditLogPage), StatusCodes.Status200OK)]
    public async Task<ActionResult<AuditLogPage>> AuditLogs(
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        [FromQuery] Guid? userId,
        [FromQuery] string? type,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        [FromQuery] string? role,
        CancellationToken cancellationToken) =>
        Ok(await _reports.GetAuditLogsAsync(from, to, userId, type, page, pageSize, cancellationToken, role));
}
