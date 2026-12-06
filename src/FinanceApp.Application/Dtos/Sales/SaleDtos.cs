using FinanceApp.Domain.Enums;

namespace FinanceApp.Application.Dtos.Sales;

/// <summary>FR-OUT-2: unit price is optional and defaults to the item's sale price.</summary>
public sealed record SaleLineRequest(Guid StockItemId, decimal Quantity, decimal? UnitPrice);

/// <summary>FR-OUT-4: a single due date or a generated instalment plan.</summary>
public sealed record InstallmentPlanRequest(string Type, DateOnly? FirstDueDate, int? Count, string? Interval);

/// <summary>API-20.</summary>
public sealed record CreateSaleRequest(
    Guid? ClientId,
    DateTime? DateUtc,
    IReadOnlyList<SaleLineRequest> Lines,
    decimal Discount,
    decimal PaidNow,
    PaymentMethod PaymentMethod,
    string? Notes,
    InstallmentPlanRequest? Plan,
    decimal? AmountTendered = null);

public sealed record SaleLineDto(
    Guid Id,
    Guid StockItemId,
    string ItemCode,
    string ItemName,
    decimal Quantity,
    decimal UnitPrice,
    decimal LineTotal);

/// <summary>BR-8: status is computed on read.</summary>
public sealed record ScheduleItemDto(
    Guid Id,
    int InstallmentNo,
    DateOnly DueDate,
    decimal Amount,
    decimal PaidAmount,
    decimal Outstanding,
    string Status);

public sealed record SaleDto(
    Guid Id,
    string Number,
    DateTime DateUtc,
    Guid ClientId,
    string? ClientName,
    bool IsWalkIn,
    decimal Subtotal,
    decimal Discount,
    decimal Total,
    decimal PaidNow,
    decimal Remaining,
    string PaymentMethod,
    string? Notes,
    string Status,
    IReadOnlyList<SaleLineDto> Lines,
    IReadOnlyList<ScheduleItemDto> Schedule,
    decimal? AmountTendered = null,
    decimal? ChangeDue = null);

public sealed record SalePage(IReadOnlyList<SaleDto> Items, int Page, int PageSize, int TotalCount);
