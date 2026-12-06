namespace FinanceApp.Application.Dtos.Reports;

/// <summary>FR-DASH / API-31.</summary>
public sealed record DashboardDto(
    decimal StockValueAtCost,
    int ItemsBelowThreshold,
    decimal TodaySales,
    decimal TotalReceivables,
    decimal OverdueReceivables,
    IReadOnlyList<DuePaymentDto> DueInNextSevenDays,
    IReadOnlyList<SalesPointDto> SalesLast30Days);

public sealed record DuePaymentDto(
    Guid ClientId,
    string ClientName,
    string Phone,
    DateOnly DueDate,
    decimal Outstanding,
    string Status);

public sealed record SalesPointDto(DateOnly Date, decimal Total);

/// <summary>FR-SET / API-32.</summary>
public sealed record WorkspaceSettingsDto(
    string Language,
    string Theme,
    string CurrencyCode,
    string CurrencySymbol,
    string DateFormat,
    decimal DefaultLowStockThreshold,
    bool AllowStaffPriceOverride,
    bool UseArabicIndicDigits);

public sealed record UpdateSettingsRequest(
    string? Language,
    string? Theme,
    string? CurrencyCode,
    string? CurrencySymbol,
    string? DateFormat,
    decimal? DefaultLowStockThreshold,
    bool? AllowStaffPriceOverride,
    bool? UseArabicIndicDigits);

/// <summary>FR-AUD / API-33.</summary>
public sealed record AuditLogDto(
    Guid Id,
    DateTime CreatedAtUtc,
    Guid? UserId,
    string? UserName,
    string Action,
    string EntityType,
    Guid? EntityId,
    string? DetailsJson);

public sealed record AuditLogPage(IReadOnlyList<AuditLogDto> Items, int Page, int PageSize, int TotalCount);
