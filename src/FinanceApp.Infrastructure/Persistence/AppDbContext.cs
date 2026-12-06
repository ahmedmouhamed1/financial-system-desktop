using FinanceApp.Application.Abstractions;
using FinanceApp.Domain.Common;
using FinanceApp.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FinanceApp.Infrastructure.Persistence;

/// <summary>
/// EF Core context. Cross-cutting concerns handled here:
/// workspace isolation through a global query filter (Section 7), UTC audit stamps,
/// decimal precision from Section 6 and the BR-10 concurrency token on stock items.
/// </summary>
public sealed class AppDbContext : DbContext, IAppDbContext
{
    private readonly ICurrentUser _currentUser;

    public AppDbContext(DbContextOptions<AppDbContext> options, ICurrentUser currentUser)
        : base(options)
    {
        _currentUser = currentUser;
    }

    public DbSet<Workspace> Workspaces => Set<Workspace>();

    public DbSet<User> Users => Set<User>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<StockItem> StockItems => Set<StockItem>();

    public DbSet<StockPriceHistory> StockPriceHistories => Set<StockPriceHistory>();

    public DbSet<StockInDocument> StockInDocuments => Set<StockInDocument>();

    public DbSet<SaleDocument> SaleDocuments => Set<SaleDocument>();

    public DbSet<StockMovement> StockMovements => Set<StockMovement>();

    public DbSet<Client> Clients => Set<Client>();

    public DbSet<ClientLedgerEntry> LedgerEntries => Set<ClientLedgerEntry>();

    public DbSet<PaymentScheduleItem> ScheduleItems => Set<PaymentScheduleItem>();

    public DbSet<Payment> Payments => Set<Payment>();

    public DbSet<PaymentAllocation> PaymentAllocations => Set<PaymentAllocation>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public DbSet<IdempotencyRecord> IdempotencyRecords => Set<IdempotencyRecord>();

    public DbSet<Shift> Shifts => Set<Shift>();

    /// <summary>
    /// Workspace id used by every global query filter. Empty when unauthenticated, which matches no rows.
    /// Reading it through the context instance (not a captured constant) keeps the filter parameterized per query.
    /// </summary>
    private Guid TenantId => _currentUser.WorkspaceId ?? Guid.Empty;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        EntityConfiguration.Configure(modelBuilder);

        // Section 7: a global query filter on WorkspaceId isolates tenants (acceptance criterion 7).
        modelBuilder.Entity<User>().HasQueryFilter(e => e.WorkspaceId == TenantId);
        modelBuilder.Entity<RefreshToken>().HasQueryFilter(e => e.WorkspaceId == TenantId);
        modelBuilder.Entity<StockItem>().HasQueryFilter(e => e.WorkspaceId == TenantId);
        modelBuilder.Entity<StockPriceHistory>().HasQueryFilter(e => e.WorkspaceId == TenantId);
        modelBuilder.Entity<StockInDocument>().HasQueryFilter(e => e.WorkspaceId == TenantId);
        modelBuilder.Entity<SaleDocument>().HasQueryFilter(e => e.WorkspaceId == TenantId);
        modelBuilder.Entity<StockMovement>().HasQueryFilter(e => e.WorkspaceId == TenantId);
        modelBuilder.Entity<Client>().HasQueryFilter(e => e.WorkspaceId == TenantId);
        modelBuilder.Entity<ClientLedgerEntry>().HasQueryFilter(e => e.WorkspaceId == TenantId);
        modelBuilder.Entity<PaymentScheduleItem>().HasQueryFilter(e => e.WorkspaceId == TenantId);
        modelBuilder.Entity<Payment>().HasQueryFilter(e => e.WorkspaceId == TenantId);
        modelBuilder.Entity<PaymentAllocation>().HasQueryFilter(e => e.WorkspaceId == TenantId);
        modelBuilder.Entity<AuditLog>().HasQueryFilter(e => e.WorkspaceId == TenantId);
        modelBuilder.Entity<IdempotencyRecord>().HasQueryFilter(e => e.WorkspaceId == TenantId);
        modelBuilder.Entity<Shift>().HasQueryFilter(e => e.WorkspaceId == TenantId);
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        ApplyAuditStamps();
        return base.SaveChangesAsync(cancellationToken);
    }

    public Task<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction> BeginTransactionAsync(
        CancellationToken cancellationToken = default) =>
        Database.BeginTransactionAsync(cancellationToken);

    private void ApplyAuditStamps()
    {
        var now = DateTime.UtcNow;

        foreach (var entry in ChangeTracker.Entries<Entity>())
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    if (entry.Entity.CreatedAtUtc == default)
                    {
                        entry.Entity.CreatedAtUtc = now;
                    }

                    entry.Entity.CreatedBy ??= _currentUser.UserId;
                    if (entry.Entity is WorkspaceEntity workspaceEntity && workspaceEntity.WorkspaceId == Guid.Empty)
                    {
                        workspaceEntity.WorkspaceId = TenantId;
                    }

                    break;

                case EntityState.Modified:
                    // BR-3: creation stamps never change.
                    entry.Entity.CreatedAtUtc = entry.OriginalValues.GetValue<DateTime>(nameof(Entity.CreatedAtUtc));
                    break;
            }
        }
    }
}
