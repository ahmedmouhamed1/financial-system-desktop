using FinanceApp.Domain.Common;
using FinanceApp.Domain.Enums;

namespace FinanceApp.Domain.Entities;

/// <summary>FR-IN-1: a Stock In document with header data and one or more lines.</summary>
public sealed class StockInDocument : WorkspaceEntity
{
    /// <summary>Sequential per workspace, for example IN-000123.</summary>
    public string Number { get; set; } = string.Empty;

    public DateTime DateUtc { get; set; } = DateTime.UtcNow;

    public string? SupplierName { get; set; }

    public string? Notes { get; set; }

    public decimal TotalCost { get; private set; }

    public DocumentStatus Status { get; set; } = DocumentStatus.Posted;

    public List<StockInLine> Lines { get; set; } = [];

    public void RecalculateTotal() => TotalCost = Lines.Sum(l => l.LineTotal);

    public void Post() => Status = DocumentStatus.Posted;

    /// <summary>BR-3: posted documents are never deleted; voiding is the only correction.</summary>
    public void Void()
    {
        if (Status == DocumentStatus.Voided)
        {
            throw new DomainRuleException(ErrorCodes.DocumentAlreadyVoided, "This document is already voided.");
        }

        Status = DocumentStatus.Voided;
    }
}

/// <summary>FR-IN-2: one item received, with name and code snapshots (BR-2).</summary>
public sealed class StockInLine
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid StockInDocumentId { get; set; }

    public Guid StockItemId { get; set; }

    public decimal Quantity { get; set; }

    public decimal UnitCost { get; set; }

    public string ItemCode { get; set; } = string.Empty;

    public string ItemName { get; set; } = string.Empty;

    public decimal LineTotal => decimal.Round(Quantity * UnitCost, 2, MidpointRounding.AwayFromZero);
}

/// <summary>FR-OUT-1: a sale document holding totals, payment plan and lines.</summary>
public sealed class SaleDocument : WorkspaceEntity
{
    /// <summary>Sequential per workspace, for example SL-000123.</summary>
    public string Number { get; set; } = string.Empty;

    public DateTime DateUtc { get; set; } = DateTime.UtcNow;

    public Guid ClientId { get; set; }

    public decimal Subtotal { get; private set; }

    public decimal Discount { get; set; }

    /// <summary>BR-4: total = sum(qty * unitPrice) - discount.</summary>
    public decimal Total { get; private set; }

    public decimal PaidNow { get; set; }

    /// <summary>FR-OUT-3: remaining = total - paid now.</summary>
    public decimal Remaining { get; private set; }

    public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.Cash;

    public string? Notes { get; set; }

    public DocumentStatus Status { get; set; } = DocumentStatus.Posted;

    public List<SaleLine> Lines { get; set; } = [];

    public List<PaymentScheduleItem> ScheduleItems { get; set; } = [];

    /// <summary>Recalculates and validates BR-4. Throws when the discount exceeds the subtotal.</summary>
    public void Recalculate()
    {
        Subtotal = decimal.Round(Lines.Sum(l => l.LineTotal), 2, MidpointRounding.AwayFromZero);
        if (Discount < 0)
        {
            Discount = 0;
        }

        if (Discount > Subtotal)
        {
            throw new DomainRuleException(
                ErrorCodes.DiscountExceedsSubtotal,
                "The discount cannot exceed the subtotal.",
                new { subtotal = Subtotal.ToString("0.00"), discount = Discount.ToString("0.00") });
        }

        Total = decimal.Round(Subtotal - Discount, 2, MidpointRounding.AwayFromZero);
        Remaining = decimal.Round(Total - PaidNow, 2, MidpointRounding.AwayFromZero);
    }

    public void Post() => Status = DocumentStatus.Posted;

    public void Void()
    {
        if (Status == DocumentStatus.Voided)
        {
            throw new DomainRuleException(ErrorCodes.DocumentAlreadyVoided, "This document is already voided.");
        }

        Status = DocumentStatus.Voided;
    }
}

/// <summary>FR-OUT-2: a sold line snapshots item name, code and unit price (BR-2).</summary>
public sealed class SaleLine
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid SaleDocumentId { get; set; }

    public Guid StockItemId { get; set; }

    public decimal Quantity { get; set; }

    public decimal UnitPrice { get; set; }

    public string ItemCode { get; set; } = string.Empty;

    public string ItemName { get; set; } = string.Empty;

    public decimal LineTotal => decimal.Round(Quantity * UnitPrice, 2, MidpointRounding.AwayFromZero);
}

/// <summary>Append-only stock ledger row. BR-2: name and code are snapshots, never joins.</summary>
public sealed class StockMovement : WorkspaceEntity
{
    public StockDocumentType DocumentType { get; set; }

    public Guid DocumentId { get; set; }

    public Guid StockItemId { get; set; }

    public string ItemCode { get; set; } = string.Empty;

    public string ItemName { get; set; } = string.Empty;

    public MovementDirection Direction { get; set; }

    public decimal Quantity { get; set; }

    public decimal UnitPrice { get; set; }

    public decimal LineTotal { get; set; }

    public DateTime DateUtc { get; set; } = DateTime.UtcNow;
}
