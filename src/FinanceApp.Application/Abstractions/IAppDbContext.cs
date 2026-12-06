using FinanceApp.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace FinanceApp.Application.Abstractions;

/// <summary>
/// The slice of the persistence layer the use cases need. Implemented by the EF Core context.
/// Every transaction-required endpoint (API-17, 20, 22, 28) wraps its work in
/// <see cref="BeginTransactionAsync"/> so stock, ledger, schedule and audit commit together (Section 8).
/// </summary>
public interface IAppDbContext
{
    DbSet<Workspace> Workspaces { get; }

    DbSet<User> Users { get; }

    DbSet<RefreshToken> RefreshTokens { get; }

    DbSet<StockItem> StockItems { get; }

    DbSet<StockPriceHistory> StockPriceHistories { get; }

    DbSet<StockInDocument> StockInDocuments { get; }

    DbSet<SaleDocument> SaleDocuments { get; }

    DbSet<StockMovement> StockMovements { get; }

    DbSet<Client> Clients { get; }

    DbSet<ClientLedgerEntry> LedgerEntries { get; }

    DbSet<PaymentScheduleItem> ScheduleItems { get; }

    DbSet<Payment> Payments { get; }

    DbSet<PaymentAllocation> PaymentAllocations { get; }

    DbSet<AuditLog> AuditLogs { get; }

    DbSet<IdempotencyRecord> IdempotencyRecords { get; }

    DbSet<Shift> Shifts { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default);
}
