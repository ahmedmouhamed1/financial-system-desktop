using FinanceApp.Application.Dtos.Sales;
using FinanceApp.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinanceApp.Api.Controllers;

/// <summary>Section 8.4: API-20..22.</summary>
[ApiController]
[Route("api/v1/sales")]
[Authorize]
public sealed class SalesController : ControllerBase
{
    private readonly SalesService _sales;

    public SalesController(SalesService sales) => _sales = sales;

    /// <summary>API-20: post a sale; stock, ledger, schedule and audit commit in one transaction.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(SaleDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] CreateSaleRequest request, CancellationToken cancellationToken)
    {
        // Section 11: the desktop client sends Idempotency-Key on POST /sales to survive retries.
        var idempotencyKey = Request.Headers["Idempotency-Key"].FirstOrDefault();
        var sale = await _sales.PostAsync(request, idempotencyKey, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, sale);
    }

    /// <summary>API-21: paged list, optionally for a single client.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(SalePage), StatusCodes.Status200OK)]
    public async Task<ActionResult<SalePage>> List(
        [FromQuery] Guid? clientId,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        CancellationToken cancellationToken) =>
        Ok(await _sales.ListAsync(clientId, page, pageSize, cancellationToken));

    /// <summary>API-21.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(SaleDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<SaleDto>> Get(Guid id, CancellationToken cancellationToken) =>
        Ok(await _sales.GetAsync(id, cancellationToken));

    /// <summary>API-22: void a sale (Admin only, BR-3).</summary>
    [HttpPost("{id:guid}/void")]
    [ProducesResponseType(typeof(SaleDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<SaleDto>> Void(Guid id, CancellationToken cancellationToken) =>
        Ok(await _sales.VoidAsync(id, cancellationToken));
}
