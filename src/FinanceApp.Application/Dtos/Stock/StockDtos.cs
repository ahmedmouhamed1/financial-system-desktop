namespace FinanceApp.Application.Dtos.Stock;

/// <summary>Paged envelope used by every list endpoint (Section 11: lists are always paged).</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

/// <summary>FR-STK-1/2: catalog row including the cached quantity.</summary>
public sealed record StockItemDto(
    Guid Id,
    string Code,
    string? Barcode,
    string NameEn,
    string? NameAr,
    string Unit,
    decimal? PurchasePrice,
    decimal SalePrice,
    decimal QuantityOnHand,
    decimal LowStockThreshold,
    string? Category,
    string? Notes,
    bool IsArchived,
    bool IsLowStock,
    string? RowVersion,
    int Version);

public sealed record CreateStockItemRequest(
    string Code,
    string NameEn,
    string? NameAr,
    string? Unit,
    decimal PurchasePrice,
    decimal SalePrice,
    decimal LowStockThreshold,
    string? Category,
    string? Notes,
    string? Barcode = null);

/// <summary>FR-STK-1: null fields are left unchanged; price fields require an Admin (API-14).</summary>
public sealed record UpdateStockItemRequest(
    string? Code,
    string? NameEn,
    string? NameAr,
    string? Unit,
    decimal? PurchasePrice,
    decimal? SalePrice,
    decimal? LowStockThreshold,
    string? Category,
    string? Notes,
    int? ExpectedVersion = null,
    string? Barcode = null);

/// <summary>FR-STK-5: who changed which price, when.</summary>
public sealed record StockPriceHistoryDto(
    Guid Id,
    decimal OldPurchasePrice,
    decimal NewPurchasePrice,
    decimal OldSalePrice,
    decimal NewSalePrice,
    Guid ChangedBy,
    DateTime ChangedAtUtc);

/// <summary>BR-2: the movement keeps its own name/code snapshots.</summary>
public sealed record StockMovementDto(
    Guid Id,
    string DocumentType,
    Guid DocumentId,
    string ItemCode,
    string ItemName,
    string Direction,
    decimal Quantity,
    decimal UnitPrice,
    decimal LineTotal,
    DateTime DateUtc);

/// <summary>Screen S7: item, its price history and its recent movements.</summary>
public sealed record StockItemDetailDto(
    StockItemDto Item,
    IReadOnlyList<StockPriceHistoryDto> PriceHistory,
    IReadOnlyList<StockMovementDto> Movements);

/// <summary>FR-IN-2: unit cost defaults to the purchase price when omitted.</summary>
public sealed record StockInLineRequest(Guid StockItemId, decimal Quantity, decimal? UnitCost);

/// <summary>API-17.</summary>
public sealed record CreateStockInRequest(
    DateTime? DateUtc,
    string? SupplierName,
    string? Notes,
    bool UpdatePurchasePrice,
    IReadOnlyList<StockInLineRequest> Lines);

public sealed record StockInLineDto(
    Guid Id,
    Guid StockItemId,
    string ItemCode,
    string ItemName,
    decimal Quantity,
    decimal UnitCost,
    decimal LineTotal);

public sealed record StockInDto(
    Guid Id,
    string Number,
    DateTime DateUtc,
    string? SupplierName,
    string? Notes,
    decimal TotalCost,
    string Status,
    IReadOnlyList<StockInLineDto> Lines);

public sealed record NextBarcodeDto(string Barcode);
