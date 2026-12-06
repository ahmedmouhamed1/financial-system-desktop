using FinanceApp.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FinanceApp.Infrastructure.Persistence;

/// <summary>
/// Structural model configuration from Section 7: lengths, decimal precision (Section 6),
/// unique indexes, relationships and the documented query indexes.
/// </summary>
internal static class EntityConfiguration
{
    public const int MoneyPrecision = 18;
    public const int MoneyScale = 2;
    public const int QuantityPrecision = 18;
    public const int QuantityScale = 3;

    public static void Configure(ModelBuilder b)
    {
        b.Entity<Workspace>(e =>
        {
            e.ToTable("Workspaces");
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.Code).HasMaxLength(32).IsRequired();
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.CurrencyCode).HasMaxLength(8).IsRequired();
            e.Property(x => x.CurrencySymbol).HasMaxLength(16).IsRequired();
            e.Property(x => x.SettingsJson).IsRequired();
        });

        b.Entity<User>(e =>
        {
            e.ToTable("Users");
            e.Property(x => x.FullName).HasMaxLength(200).IsRequired();
            e.Property(x => x.Email).HasMaxLength(320).IsRequired();
            e.Property(x => x.PasswordHash).HasMaxLength(512).IsRequired();
            e.Property(x => x.PreferredLanguage).HasMaxLength(8).IsRequired();
            e.Property(x => x.RejectionReason).HasMaxLength(500);
            e.Property(x => x.Role).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
            e.HasIndex(x => new { x.WorkspaceId, x.Email }).IsUnique();
            e.HasIndex(x => new { x.WorkspaceId, x.Status });
        });

        b.Entity<RefreshToken>(e =>
        {
            e.ToTable("RefreshTokens");
            e.Property(x => x.TokenHash).HasMaxLength(128).IsRequired();
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasIndex(x => new { x.UserId, x.ExpiresAtUtc });
        });

        b.Entity<StockItem>(e =>
        {
            e.ToTable("StockItems");
            e.Property(x => x.Code).HasMaxLength(64).IsRequired();
            e.Property(x => x.Barcode).HasMaxLength(64);
            e.Property(x => x.NameEn).HasMaxLength(200).IsRequired();
            e.Property(x => x.NameAr).HasMaxLength(200);
            e.Property(x => x.Unit).HasMaxLength(32).IsRequired();
            e.Property(x => x.Category).HasMaxLength(120);
            e.Property(x => x.Notes).HasMaxLength(1000);
            e.Property(x => x.PurchasePrice).HasPrecision(MoneyPrecision, MoneyScale);
            e.Property(x => x.SalePrice).HasPrecision(MoneyPrecision, MoneyScale);
            e.Property(x => x.QuantityOnHand).HasPrecision(QuantityPrecision, QuantityScale);
            e.Property(x => x.LowStockThreshold).HasPrecision(QuantityPrecision, QuantityScale);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasIndex(x => new { x.WorkspaceId, x.Code }).IsUnique();
            e.HasIndex(x => new { x.WorkspaceId, x.IsArchived });
            e.HasIndex(x => new { x.WorkspaceId, x.Barcode }).IsUnique();
        });

        b.Entity<StockPriceHistory>(e =>
        {
            e.ToTable("StockPriceHistory");
            e.Property(x => x.OldPurchasePrice).HasPrecision(MoneyPrecision, MoneyScale);
            e.Property(x => x.NewPurchasePrice).HasPrecision(MoneyPrecision, MoneyScale);
            e.Property(x => x.OldSalePrice).HasPrecision(MoneyPrecision, MoneyScale);
            e.Property(x => x.NewSalePrice).HasPrecision(MoneyPrecision, MoneyScale);
            e.HasOne<StockItem>().WithMany().HasForeignKey(x => x.StockItemId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.StockItemId, x.ChangedAtUtc });
        });

        b.Entity<StockInDocument>(e =>
        {
            e.ToTable("StockInDocuments");
            e.Property(x => x.Number).HasMaxLength(32).IsRequired();
            e.Property(x => x.SupplierName).HasMaxLength(200);
            e.Property(x => x.Notes).HasMaxLength(1000);
            e.Property(x => x.TotalCost).HasPrecision(MoneyPrecision, MoneyScale);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
            e.HasIndex(x => new { x.WorkspaceId, x.Number }).IsUnique();
            e.HasMany(x => x.Lines).WithOne().HasForeignKey(x => x.StockInDocumentId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<StockInLine>(e =>
        {
            e.ToTable("StockInLines");
            e.Property(x => x.ItemCode).HasMaxLength(64).IsRequired();
            e.Property(x => x.ItemName).HasMaxLength(200).IsRequired();
            e.Property(x => x.Quantity).HasPrecision(QuantityPrecision, QuantityScale);
            e.Property(x => x.UnitCost).HasPrecision(MoneyPrecision, MoneyScale);
            e.HasIndex(x => x.StockItemId);
        });

        b.Entity<Shift>(e =>
        {
            e.ToTable("Shifts");
            e.Property(x => x.Number).HasMaxLength(32).IsRequired();
            e.Property(x => x.Notes).HasMaxLength(500);
            e.Property(x => x.OpeningCash).HasPrecision(MoneyPrecision, MoneyScale);
            e.Property(x => x.CountedCash).HasPrecision(MoneyPrecision, MoneyScale);
            e.Property(x => x.CashTotal).HasPrecision(MoneyPrecision, MoneyScale);
            e.Property(x => x.TransferTotal).HasPrecision(MoneyPrecision, MoneyScale);
            e.Property(x => x.OtherTotal).HasPrecision(MoneyPrecision, MoneyScale);
            e.Ignore(x => x.IsOpen);
            e.HasIndex(x => new { x.WorkspaceId, x.Number }).IsUnique();
            e.HasIndex(x => new { x.WorkspaceId, x.UserId, x.ClosedAtUtc });
        });

        b.Entity<SaleDocument>(e =>
        {
            e.ToTable("SaleDocuments");
            e.Property(x => x.Number).HasMaxLength(32).IsRequired();
            e.Property(x => x.Notes).HasMaxLength(1000);
            e.Property(x => x.Subtotal).HasPrecision(MoneyPrecision, MoneyScale);
            e.Property(x => x.Discount).HasPrecision(MoneyPrecision, MoneyScale);
            e.Property(x => x.Total).HasPrecision(MoneyPrecision, MoneyScale);
            e.Property(x => x.PaidNow).HasPrecision(MoneyPrecision, MoneyScale);
            e.Property(x => x.Remaining).HasPrecision(MoneyPrecision, MoneyScale);
            e.Property(x => x.PaymentMethod).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
            e.HasIndex(x => new { x.WorkspaceId, x.Number }).IsUnique();
            e.HasIndex(x => new { x.ClientId, x.DateUtc });
            e.HasMany(x => x.Lines).WithOne().HasForeignKey(x => x.SaleDocumentId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Client>().WithMany().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<SaleLine>(e =>
        {
            e.ToTable("SaleLines");
            e.Property(x => x.ItemCode).HasMaxLength(64).IsRequired();
            e.Property(x => x.ItemName).HasMaxLength(200).IsRequired();
            e.Property(x => x.Quantity).HasPrecision(QuantityPrecision, QuantityScale);
            e.Property(x => x.UnitPrice).HasPrecision(MoneyPrecision, MoneyScale);
            e.HasIndex(x => x.StockItemId);
        });

        b.Entity<StockMovement>(e =>
        {
            e.ToTable("StockMovements");
            e.Property(x => x.ItemCode).HasMaxLength(64).IsRequired();
            e.Property(x => x.ItemName).HasMaxLength(200).IsRequired();
            e.Property(x => x.DocumentType).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.Direction).HasConversion<string>().HasMaxLength(8);
            e.Property(x => x.Quantity).HasPrecision(QuantityPrecision, QuantityScale);
            e.Property(x => x.UnitPrice).HasPrecision(MoneyPrecision, MoneyScale);
            e.Property(x => x.LineTotal).HasPrecision(MoneyPrecision, MoneyScale);
            e.HasOne<StockItem>().WithMany().HasForeignKey(x => x.StockItemId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.WorkspaceId, x.StockItemId, x.DateUtc });
            e.HasIndex(x => new { x.DocumentType, x.DocumentId });
        });

        b.Entity<Client>(e =>
        {
            e.ToTable("Clients");
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.Phone).HasMaxLength(32).IsRequired();
            e.Property(x => x.Phone2).HasMaxLength(32);
            e.Property(x => x.Address).HasMaxLength(500);
            e.Property(x => x.Notes).HasMaxLength(1000);
            e.HasIndex(x => new { x.WorkspaceId, x.Phone }).IsUnique();
        });

        b.Entity<ClientLedgerEntry>(e =>
        {
            e.ToTable("ClientLedgerEntries");
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.ReferenceType).HasMaxLength(64).IsRequired();
            e.Property(x => x.ReferenceNumber).HasMaxLength(32);
            e.Property(x => x.Description).HasMaxLength(500);
            e.Property(x => x.Debit).HasPrecision(MoneyPrecision, MoneyScale);
            e.Property(x => x.Credit).HasPrecision(MoneyPrecision, MoneyScale);
            e.Property(x => x.BalanceAfter).HasPrecision(MoneyPrecision, MoneyScale);
            e.HasOne<Client>().WithMany(x => x.LedgerEntries).HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.ClientId, x.DateUtc });
            e.HasIndex(x => new { x.ClientId, x.Sequence });
        });

        b.Entity<PaymentScheduleItem>(e =>
        {
            e.ToTable("PaymentScheduleItems");
            e.Property(x => x.DueDate).HasColumnType("date");
            e.Property(x => x.Amount).HasPrecision(MoneyPrecision, MoneyScale);
            e.Property(x => x.PaidAmount).HasPrecision(MoneyPrecision, MoneyScale);
            e.HasOne<Client>().WithMany(x => x.ScheduleItems).HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<SaleDocument>().WithMany(x => x.ScheduleItems).HasForeignKey(x => x.SaleDocumentId).OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(x => new { x.ClientId, x.DueDate });
        });

        b.Entity<Payment>(e =>
        {
            e.ToTable("Payments");
            e.Property(x => x.Amount).HasPrecision(MoneyPrecision, MoneyScale);
            e.Property(x => x.Method).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.Number).HasMaxLength(32);
            e.HasIndex(x => new { x.WorkspaceId, x.Number });
            e.Property(x => x.Note).HasMaxLength(500);
            e.HasOne<Client>().WithMany(x => x.Payments).HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Allocations).WithOne().HasForeignKey(x => x.PaymentId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.ClientId, x.DateUtc });
        });

        b.Entity<PaymentAllocation>(e =>
        {
            e.ToTable("PaymentAllocations");
            e.Property(x => x.Amount).HasPrecision(MoneyPrecision, MoneyScale);
            e.HasOne<PaymentScheduleItem>().WithMany().HasForeignKey(x => x.ScheduleItemId).OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(x => x.PaymentId);
            e.HasIndex(x => x.ScheduleItemId);
        });

        b.Entity<AuditLog>(e =>
        {
            e.ToTable("AuditLogs");
            e.Property(x => x.Action).HasMaxLength(64).IsRequired();
            e.Property(x => x.EntityType).HasMaxLength(64).IsRequired();
            e.Property(x => x.DetailsJson).HasMaxLength(4000);
            e.HasIndex(x => new { x.WorkspaceId, x.CreatedAtUtc });
            e.HasIndex(x => new { x.WorkspaceId, x.UserId });
        });

        b.Entity<IdempotencyRecord>(e =>
        {
            e.ToTable("IdempotencyRecords");
            e.Property(x => x.Key).HasMaxLength(128).IsRequired();
            e.Property(x => x.Endpoint).HasMaxLength(64).IsRequired();
            e.HasIndex(x => new { x.WorkspaceId, x.Endpoint, x.Key }).IsUnique();
        });
    }
}
