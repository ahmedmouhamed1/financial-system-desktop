using FinanceApp.Application.Dtos.Stock;
using FinanceApp.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinanceApp.Api.Controllers;

/// <summary>Section 8.3: API-17..19 (stock in).</summary>
[ApiController]
[Route("api/v1/stock-in")]
[Authorize(Roles = RoleGroups.Management)]
public sealed class StockInController : ControllerBase
{
    private readonly StockInService _stockIn;

    public StockInController(StockInService stockIn) => _stockIn = stockIn;

    /// <summary>API-17: create a stock-in document; one transaction for stock, movements and audit.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(StockInDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] CreateStockInRequest request, CancellationToken cancellationToken)
    {
        var document = await _stockIn.CreateAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, document);
    }

    /// <summary>API-18: list documents.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<StockInDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<StockInDto>>> List(
        [FromQuery] string? search,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        CancellationToken cancellationToken) =>
        Ok(await _stockIn.ListAsync(search, page, pageSize, cancellationToken));

    /// <summary>API-18: one document with its lines.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(StockInDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<StockInDto>> Get(Guid id, CancellationToken cancellationToken) =>
        Ok(await _stockIn.GetAsync(id, cancellationToken));

    /// <summary>API-19: void a document (Admin only, BR-3).</summary>
    [HttpPost("{id:guid}/void")]
    [ProducesResponseType(typeof(StockInDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<StockInDto>> Void(Guid id, CancellationToken cancellationToken) =>
        Ok(await _stockIn.VoidAsync(id, cancellationToken));
}
