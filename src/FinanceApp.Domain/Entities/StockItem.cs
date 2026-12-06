using FinanceApp.Domain.Common;

namespace FinanceApp.Domain.Entities;

/// <summary>FR-STK-1: catalog item with code, name, prices and the cached quantity of FR-STK-2.</summary>
public sealed class StockItem : WorkspaceEntity
{
    public string Code { get; set; } = string.Empty;

    /// <summary>
    /// Scannable barcode (EAN-13, EAN-8, UPC-A or a Code 128 value). Optional and unique per workspace.
    /// Manufacturer barcodes are stored as printed; generated ones use the in-store EAN-13 prefix.
    /// </summary>
    public string? Barcode { get; set; }

    public string NameEn { get; set; } = string.Empty;

    public string? NameAr { get; set; }

    /// <summary>piece | kg | box | any custom unit (FR-STK-1).</summary>
    public string Unit { get; set; } = "piece";

    public decimal PurchasePrice { get; set; }

    public decimal SalePrice { get; set; }

    /// <summary>BR-1: derived from movements and cached here for fast lists (FR-STK-2).</summary>
    public decimal QuantityOnHand { get; set; }

    public decimal LowStockThreshold { get; set; }

    public string? Category { get; set; }

    public string? Notes { get; set; }

    public bool IsArchived { get; set; }

    /// <summary>BR-10: optimistic concurrency token. A conflicting write returns HTTP 409.</summary>
    public byte[]? RowVersion { get; set; }

    /// <summary>
    /// Provider-agnostic concurrency counter, incremented on every edit. SQL Server relies on
    /// <see cref="RowVersion"/>; this counter lets the API enforce BR-10 on every provider and gives the
    /// desktop client a value it can echo back when saving an edit form.
    /// </summary>
    public int Version { get; set; }

    public bool IsLowStock => LowStockThreshold > 0 && QuantityOnHand <= LowStockThreshold;

    /// <summary>Section 9.1: show the name matching the locale, fall back to the other one. Code is never translated.</summary>
    public string DisplayName(string? languageCode) =>
        string.Equals(languageCode, "ar", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(NameAr)
            ? NameAr!
            : NameEn;

    public void Increase(decimal quantity)
    {
        if (quantity <= 0)
        {
            throw new DomainRuleException(ErrorCodes.InvalidReference, "Quantity must be greater than zero.");
        }

        QuantityOnHand += quantity;
    }

    /// <summary>BR-1/FR-OUT-6: stock can never go negative; the caller rolls the transaction back.</summary>
    public void Decrease(decimal quantity)
    {
        if (quantity <= 0)
        {
            throw new DomainRuleException(ErrorCodes.InvalidReference, "Quantity must be greater than zero.");
        }

        if (quantity > QuantityOnHand)
        {
            throw new DomainRuleException(
                ErrorCodes.StockInsufficient,
                $"Not enough stock for {NameEn} ({Code}). Available: {QuantityOnHand:0.###}",
                new { itemName = NameEn, itemCode = Code, available = QuantityOnHand.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) });
        }

        QuantityOnHand -= quantity;
    }

    public static string NormalizeCode(string code) => code.Trim().ToUpperInvariant();

    /// <summary>Barcodes are compared exactly, without surrounding whitespace or scanner control characters.</summary>
    public static string? NormalizeBarcode(string? barcode)
    {
        if (string.IsNullOrWhiteSpace(barcode))
        {
            return null;
        }

        var cleaned = new string(barcode.Where(c => !char.IsControl(c)).ToArray()).Trim();
        return cleaned.Length == 0 ? null : cleaned;
    }
}

/// <summary>FR-STK-5: every price change is auditable.</summary>
public sealed class StockPriceHistory : WorkspaceEntity
{
    public Guid StockItemId { get; set; }

    public decimal OldPurchasePrice { get; set; }

    public decimal NewPurchasePrice { get; set; }

    public decimal OldSalePrice { get; set; }

    public decimal NewSalePrice { get; set; }

    public Guid ChangedBy { get; set; }

    public DateTime ChangedAtUtc { get; set; } = DateTime.UtcNow;
}
