using FinanceApp.Domain.Common;

namespace FinanceApp.Domain.Entities;

/// <summary>
/// A cashier's shift at the till: opened with the cash in the drawer, closed with the counted cash.
/// Sales and payments the user records while the shift is open belong to it (matched by user and time).
/// Totals are frozen on the shift when it closes so the closing report never changes afterwards.
/// </summary>
public sealed class Shift : WorkspaceEntity
{
    /// <summary>SH-000001...</summary>
    public string Number { get; set; } = string.Empty;

    public Guid UserId { get; set; }

    public DateTime OpenedAtUtc { get; set; }

    public DateTime? ClosedAtUtc { get; set; }

    /// <summary>Cash in the drawer when the shift started.</summary>
    public decimal OpeningCash { get; set; }

    /// <summary>Cash counted in the drawer at closing.</summary>
    public decimal? CountedCash { get; set; }

    // Frozen at closing.
    public decimal CashTotal { get; set; }

    public decimal TransferTotal { get; set; }

    public decimal OtherTotal { get; set; }

    public int SalesCount { get; set; }

    public string? Notes { get; set; }

    public bool IsOpen => ClosedAtUtc is null;
}
