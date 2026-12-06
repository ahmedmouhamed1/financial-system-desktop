using FinanceApp.Application.Dtos.Clients;
using FinanceApp.Application.Services;
using FinanceApp.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinanceApp.Api.Controllers;

/// <summary>Section 8.5: API-23..30.</summary>
[ApiController]
[Route("api/v1/clients")]
[Authorize]
public sealed class ClientsController : ControllerBase
{
    private readonly ClientService _clients;
    private readonly ClientAccountService _account;

    public ClientsController(ClientService clients, ClientAccountService account)
    {
        _clients = clients;
        _account = account;
    }

    /// <summary>API-23: paged list with search, balance and overdue filters.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(ClientPage), StatusCodes.Status200OK)]
    public async Task<ActionResult<ClientPage>> List(
        [FromQuery] string? search,
        [FromQuery] bool? hasBalance,
        [FromQuery] bool? overdue,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        CancellationToken cancellationToken) =>
        Ok(await _clients.ListAsync(search, hasBalance, overdue, page, pageSize, cancellationToken));

    /// <summary>Exact lookup by mobile number for the cashier screen. 404 when no customer has it.</summary>
    [HttpGet("by-phone/{phone}")]
    [ProducesResponseType(typeof(ClientDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ClientDto>> ByPhone(string phone, CancellationToken cancellationToken) =>
        Ok(await _clients.FindByPhoneAsync(phone, cancellationToken));

    /// <summary>API-24: create a client (name and phone required, phone unique per workspace).</summary>
    [HttpPost]
    [ProducesResponseType(typeof(ClientDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] CreateClientRequest request, CancellationToken cancellationToken)
    {
        var client = await _clients.CreateAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, client);
    }

    /// <summary>API-24: update a client.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(ClientDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ClientDto>> Update(
        Guid id,
        [FromBody] UpdateClientRequest request,
        CancellationToken cancellationToken) =>
        Ok(await _clients.UpdateAsync(id, request, cancellationToken));

    /// <summary>API-25: summary (total, paid, remaining, next due, overdue).</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ClientSummaryDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ClientSummaryDto>> Get(Guid id, CancellationToken cancellationToken) =>
        Ok(await _account.GetSummaryAsync(id, cancellationToken));

    /// <summary>API-25 alias used by the profile header.</summary>
    [HttpGet("{id:guid}/summary")]
    [ProducesResponseType(typeof(ClientSummaryDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ClientSummaryDto>> Summary(Guid id, CancellationToken cancellationToken) =>
        Ok(await _account.GetSummaryAsync(id, cancellationToken));

    /// <summary>API-26: the account log.</summary>
    [HttpGet("{id:guid}/ledger")]
    [ProducesResponseType(typeof(LedgerPage), StatusCodes.Status200OK)]
    public async Task<ActionResult<LedgerPage>> Ledger(
        Guid id,
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        CancellationToken cancellationToken) =>
        Ok(await _account.GetLedgerAsync(id, from, to, page, pageSize, cancellationToken));

    /// <summary>API-27: the payment schedule with computed status.</summary>
    [HttpGet("{id:guid}/schedule")]
    [ProducesResponseType(typeof(IReadOnlyList<ClientScheduleItemDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ClientScheduleItemDto>>> Schedule(
        Guid id,
        CancellationToken cancellationToken) =>
        Ok(await _account.GetScheduleAsync(id, cancellationToken));

    /// <summary>API-28: record a payment, allocated oldest instalment first (BR-7).</summary>
    [Authorize(Roles = RoleGroups.BackOffice)]
    [HttpPost("{id:guid}/payments")]
    [ProducesResponseType(typeof(PaymentDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> RecordPayment(
        Guid id,
        [FromBody] RecordPaymentRequest request,
        CancellationToken cancellationToken)
    {
        var idempotencyKey = Request.Headers["Idempotency-Key"].FirstOrDefault();
        var payment = await _account.RecordPaymentAsync(id, request, idempotencyKey, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, payment);
    }

    /// <summary>API-29: manual adjustment (Admin only).</summary>
    [Authorize(Roles = RoleGroups.BackOffice)]
    [HttpPost("{id:guid}/adjustments")]
    [ProducesResponseType(typeof(LedgerEntryDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> Adjust(
        Guid id,
        [FromBody] AdjustmentRequest request,
        CancellationToken cancellationToken)
    {
        var entry = await _account.AddAdjustmentAsync(id, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, entry);
    }

    /// <summary>
    /// API-30: the client statement. CSV is produced by the API; the Flutter client renders PDF/XLSX with
    /// the `pdf`/`excel` packages declared in Section 2.2.
    /// </summary>
    [Authorize(Roles = RoleGroups.BackOffice)]
    [HttpGet("{id:guid}/statement")]
    [Produces("text/csv")]
    public async Task<IActionResult> Statement(
        Guid id,
        [FromQuery] string format = "csv",
        CancellationToken cancellationToken = default)
    {
        if (!string.Equals(format, "csv", StringComparison.OrdinalIgnoreCase))
        {
            throw new DomainRuleException(
                ErrorCodes.ExportFormatUnsupported,
                "Only CSV is produced by the API; PDF and XLSX are exported by the desktop client.");
        }

        var (clientName, csv) = await _account.BuildStatementCsvAsync(id, cancellationToken);
        var bytes = System.Text.Encoding.UTF8.GetPreamble()
            .Concat(System.Text.Encoding.UTF8.GetBytes(csv))
            .ToArray();

        return File(bytes, "text/csv; charset=utf-8", $"statement-{clientName}.csv");
    }
}
