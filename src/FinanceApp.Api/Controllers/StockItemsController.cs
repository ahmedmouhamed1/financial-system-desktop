using FinanceApp.Application.Dtos.Stock;
using FinanceApp.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinanceApp.Api.Controllers;

/// <summary>Section 8.3: API-12..16.</summary>
[ApiController]
[Route("api/v1/stock-items")]
[Authorize]
public sealed class StockItemsController : ControllerBase
{
    private readonly StockItemService _items;

    public StockItemsController(StockItemService items) => _items = items;

    /// <summary>API-12: paged list with search, filters and sorting (FR-STK-3).</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<StockItemDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<StockItemDto>>> List(
        [FromQuery] string? search,
        [FromQuery] bool? lowStock,
        [FromQuery] bool? archived,
        [FromQuery] string? sort,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        CancellationToken cancellationToken) =>
        Ok(await _items.ListAsync(search, lowStock, archived, sort, page, pageSize, cancellationToken));

    /// <summary>Screen S7: item with price history and movements.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(StockItemDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<StockItemDetailDto>> Get(Guid id, CancellationToken cancellationToken) =>
        Ok(await _items.GetAsync(id, cancellationToken));

    /// <summary>Scanner lookup by barcode (falls back to the item code). 404 BARCODE_NOT_FOUND when unknown.</summary>
    [HttpGet("by-barcode/{barcode}")]
    [ProducesResponseType(typeof(StockItemDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<StockItemDto>> ByBarcode(string barcode, CancellationToken cancellationToken) =>
        Ok(await _items.FindByBarcodeAsync(barcode, cancellationToken));

    /// <summary>The next free in-store EAN-13, for the "generate" button of a new item form.</summary>
    [Authorize(Roles = RoleGroups.Management)]
    [HttpGet("next-barcode")]
    [ProducesResponseType(typeof(NextBarcodeDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<NextBarcodeDto>> NextBarcode(CancellationToken cancellationToken) =>
        Ok(new NextBarcodeDto(await _items.NextInStoreBarcodeAsync(cancellationToken)));

    /// <summary>Assigns an in-store EAN-13 to an existing item without a barcode.</summary>
    [Authorize(Roles = RoleGroups.Management)]
    [HttpPost("{id:guid}/generate-barcode")]
    [ProducesResponseType(typeof(StockItemDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<StockItemDto>> GenerateBarcode(Guid id, CancellationToken cancellationToken) =>
        Ok(await _items.GenerateBarcodeAsync(id, cancellationToken));

    /// <summary>API-13: create an item.</summary>
    [Authorize(Roles = RoleGroups.Management)]
    [HttpPost]
    [ProducesResponseType(typeof(StockItemDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] CreateStockItemRequest request, CancellationToken cancellationToken)
    {
        var item = await _items.CreateAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, item);
    }

    /// <summary>API-14: update an item; price changes require an Admin (Section 3).</summary>
    [Authorize(Roles = RoleGroups.Management)]
    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(StockItemDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<StockItemDto>> Update(
        Guid id,
        [FromBody] UpdateStockItemRequest request,
        CancellationToken cancellationToken) =>
        Ok(await _items.UpdateAsync(id, request, cancellationToken));

    /// <summary>API-15: archive instead of delete (FR-STK-6).</summary>
    [Authorize(Roles = RoleGroups.Management)]
    [HttpPost("{id:guid}/archive")]
    [ProducesResponseType(typeof(StockItemDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<StockItemDto>> Archive(Guid id, CancellationToken cancellationToken) =>
        Ok(await _items.ArchiveAsync(id, cancellationToken));

    /// <summary>API-16: movement history.</summary>
    [Authorize(Roles = RoleGroups.BackOffice)]
    [HttpGet("{id:guid}/movements")]
    [ProducesResponseType(typeof(IReadOnlyList<StockMovementDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<StockMovementDto>>> Movements(
        Guid id,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        CancellationToken cancellationToken) =>
        Ok(await _items.GetMovementsAsync(id, page, pageSize, cancellationToken));
}
