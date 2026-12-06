namespace FinanceApp.Application.Dtos.Shifts;

public sealed record OpenShiftRequest(decimal OpeningCash);

public sealed record CloseShiftRequest(decimal CountedCash, string? Notes);

/// <summary>
/// A shift with its income split by payment method. Only selling amounts: no cost or profit, so cashiers
/// can see their own shift.
/// </summary>
public sealed record ShiftDto(
    Guid Id,
    string Number,
    Guid UserId,
    string? UserName,
    DateTime OpenedAtUtc,
    DateTime? ClosedAtUtc,
    bool IsOpen,
    decimal OpeningCash,
    int SalesCount,
    decimal CashTotal,
    decimal TransferTotal,
    decimal OtherTotal,
    decimal TotalIncome,
    decimal ExpectedCash,
    decimal? CountedCash,
    decimal? CashDifference,
    string? Notes);

public sealed record ShiftPage(IReadOnlyList<ShiftDto> Items, int Page, int PageSize, int TotalCount);
