using FinanceApp.Domain.Enums;

namespace FinanceApp.Application.Dtos.Clients;

/// <summary>FR-CLI-3 tab 1: totals, next due and overdue.</summary>
public sealed record ClientSummaryDto(
    Guid Id,
    string Name,
    string Phone,
    decimal Balance,
    decimal TotalPurchases,
    decimal TotalPaid,
    decimal NextDueAmount,
    DateOnly? NextDueDate,
    decimal OverdueAmount);

/// <summary>FR-CLI-3 tab 2: one row of the account log.</summary>
public sealed record LedgerEntryDto(
    Guid Id,
    DateTime DateUtc,
    string Type,
    string? ReferenceNumber,
    string? Description,
    decimal Debit,
    decimal Credit,
    decimal BalanceAfter,
    Guid? UserId,
    IReadOnlyList<string> Items);

public sealed record LedgerPage(IReadOnlyList<LedgerEntryDto> Items, int Page, int PageSize, int TotalCount);

/// <summary>FR-CLI-3 tab 3.</summary>
public sealed record ClientScheduleItemDto(
    Guid Id,
    Guid SaleDocumentId,
    int InstallmentNo,
    DateOnly DueDate,
    decimal Amount,
    decimal PaidAmount,
    decimal Outstanding,
    string Status);

/// <summary>API-28.</summary>
public sealed record RecordPaymentRequest(decimal Amount, DateTime? DateUtc, PaymentMethod Method, string? Note);

public sealed record PaymentAllocationDto(Guid ScheduleItemId, decimal Amount);

public sealed record PaymentDto(
    Guid Id,
    string? Number,
    Guid ClientId,
    DateTime DateUtc,
    decimal Amount,
    string Method,
    string? Note,
    string Status,
    IReadOnlyList<PaymentAllocationDto> Allocations);

/// <summary>API-29: an Admin-only manual debit or credit with a required reason.</summary>
public sealed record AdjustmentRequest(string Type, decimal Amount, string Reason);
