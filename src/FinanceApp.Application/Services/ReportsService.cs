using FinanceApp.Application.Abstractions;
using FinanceApp.Application.Common;
using FinanceApp.Application.Dtos.Reports;
using FinanceApp.Domain.Entities;
using FinanceApp.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace FinanceApp.Application.Services;

/// <summary>FR-DASH, FR-SET and FR-AUD behind API-31..33.</summary>
public sealed class ReportsService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUser _currentUser;
    private readonly IDateTimeProvider _clock;
    private readonly IAuditService _audit;
    private readonly IMessageLocalizer _messages;

    public ReportsService(
        IAppDbContext db,
        ICurrentUser currentUser,
        IDateTimeProvider clock,
        IAuditService audit,
        IMessageLocalizer messages)
    {
        _db = db;
        _currentUser = currentUser;
        _clock = clock;
        _audit = audit;
        _messages = messages;
    }

    /// <summary>API-31: the numbers the dashboard shows, all derived from stock, ledger and schedule.</summary>
    public async Task<DashboardDto> GetDashboardAsync(CancellationToken cancellationToken = default)
    {
        var today = _clock.TodayLocal;
        var (todayStartUtc, todayEndUtc) = ToUtcRange(today, today);
        var (monthStartUtc, _) = ToUtcRange(today.AddDays(-29), today);
        var nextWeek = today.AddDays(7);

        var stockValue = await _db.StockItems
            .Where(i => !i.IsArchived)
            .SumAsync(i => (decimal?)(i.QuantityOnHand * i.PurchasePrice), cancellationToken) ?? 0m;

        var belowThreshold = await _db.StockItems
            .CountAsync(i => !i.IsArchived && i.LowStockThreshold > 0 && i.QuantityOnHand <= i.LowStockThreshold, cancellationToken);

        var todaySales = await _db.SaleDocuments
            .Where(d => d.Status == DocumentStatus.Posted && d.DateUtc >= todayStartUtc && d.DateUtc < todayEndUtc)
            .SumAsync(d => (decimal?)d.Total, cancellationToken) ?? 0m;

        var receivables = await _db.LedgerEntries
            .SumAsync(e => (decimal?)(e.Debit - e.Credit), cancellationToken) ?? 0m;

        var outstandingSchedules = await _db.ScheduleItems
            .Where(s => s.PaidAmount < s.Amount)
            .Select(s => new { s.ClientId, s.DueDate, Outstanding = s.Amount - s.PaidAmount })
            .ToListAsync(cancellationToken);

        var overdue = outstandingSchedules.Where(s => s.DueDate < today).Sum(s => s.Outstanding);

        var clientIds = outstandingSchedules
            .Where(s => s.DueDate >= today && s.DueDate <= nextWeek)
            .Select(s => s.ClientId)
            .Distinct()
            .ToList();

        var clients = await _db.Clients
            .AsNoTracking()
            .Where(c => clientIds.Contains(c.Id))
            .Select(c => new { c.Id, c.Name, c.Phone })
            .ToDictionaryAsync(c => c.Id, cancellationToken);

        var dueSoon = outstandingSchedules
            .Where(s => s.DueDate >= today && s.DueDate <= nextWeek)
            .OrderBy(s => s.DueDate)
            .Select(s => new DuePaymentDto(
                s.ClientId,
                clients.TryGetValue(s.ClientId, out var client) ? client.Name : string.Empty,
                clients.TryGetValue(s.ClientId, out var clientInfo) ? clientInfo.Phone : string.Empty,
                s.DueDate,
                s.Outstanding,
                s.DueDate == today ? nameof(InstallmentStatus.DueToday) : nameof(InstallmentStatus.Upcoming)))
            .ToList();

        var salesWindow = await _db.SaleDocuments
            .AsNoTracking()
            .Where(d => d.Status == DocumentStatus.Posted && d.DateUtc >= monthStartUtc)
            .Select(d => new { d.DateUtc, d.Total })
            .ToListAsync(cancellationToken);

        var byDay = salesWindow
            .GroupBy(d => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(d.DateUtc, TimeZoneInfo.Local)))
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Total));

        var series = Enumerable.Range(0, 30)
            .Select(offset => today.AddDays(-29 + offset))
            .Select(date => new SalesPointDto(date, byDay.GetValueOrDefault(date, 0m)))
            .ToList();

        return new DashboardDto(stockValue, belowThreshold, todaySales, receivables, overdue, dueSoon, series);
    }

    /// <summary>API-32 read.</summary>
    public async Task<WorkspaceSettingsDto> GetSettingsAsync(CancellationToken cancellationToken = default)
    {
        var workspace = await LoadWorkspaceAsync(cancellationToken);
        var settings = workspace.GetSettings();

        return new WorkspaceSettingsDto(
            settings.Language,
            settings.Theme,
            workspace.CurrencyCode,
            workspace.CurrencySymbol,
            settings.DateFormat,
            settings.DefaultLowStockThreshold,
            settings.AllowStaffPriceOverride,
            settings.UseArabicIndicDigits);
    }

    /// <summary>API-32 write (Admin/Host).</summary>
    public async Task<WorkspaceSettingsDto> UpdateSettingsAsync(
        UpdateSettingsRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!PermissionRules.CanManageSettings(_currentUser.Role))
        {
            throw new ForbiddenAppException();
        }

        ArgumentNullException.ThrowIfNull(request);

        var workspace = await LoadWorkspaceAsync(cancellationToken);
        var settings = workspace.GetSettings();

        if (request.Language is not null)
        {
            var language = request.Language.Trim().ToLowerInvariant();
            if (language is not ("en" or "ar"))
            {
                throw FieldError("language", _messages.Get("INVALID_LANGUAGE", _currentUser.Language));
            }

            settings.Language = language;
        }

        if (request.Theme is not null)
        {
            var theme = request.Theme.Trim().ToLowerInvariant();
            if (theme is not ("light" or "dark"))
            {
                throw FieldError("theme", _messages.Get("INVALID_THEME", _currentUser.Language));
            }

            settings.Theme = theme;
        }

        if (request.DateFormat is not null)
        {
            settings.DateFormat = request.DateFormat.Trim();
        }

        if (request.DefaultLowStockThreshold is { } threshold)
        {
            settings.DefaultLowStockThreshold = Math.Max(0, threshold);
        }

        if (request.AllowStaffPriceOverride is { } allow)
        {
            settings.AllowStaffPriceOverride = allow;
        }

        if (request.UseArabicIndicDigits is { } digits)
        {
            settings.UseArabicIndicDigits = digits;
        }

        if (request.CurrencyCode is not null)
        {
            workspace.CurrencyCode = request.CurrencyCode.Trim().ToUpperInvariant();
        }

        if (request.CurrencySymbol is not null)
        {
            workspace.CurrencySymbol = request.CurrencySymbol.Trim();
        }

        workspace.SetSettings(settings);
        _audit.Write(AuditActions.SettingsChange, nameof(Workspace), workspace.Id, new
        {
            language = settings.Language,
            theme = settings.Theme,
            currency = workspace.CurrencyCode,
            allowStaffPriceOverride = settings.AllowStaffPriceOverride,
        });

        await _db.SaveChangesAsync(cancellationToken);

        return await GetSettingsAsync(cancellationToken);
    }

    /// <summary>API-33: the audit trail, filterable by date, user and type (Admin only).</summary>
    public async Task<AuditLogPage> GetAuditLogsAsync(
        DateOnly? from,
        DateOnly? to,
        Guid? userId,
        string? type,
        int? page,
        int? pageSize,
        CancellationToken cancellationToken = default,
        string? role = null)
    {
        if (!PermissionRules.CanViewReports(_currentUser.Role))
        {
            throw new ForbiddenAppException();
        }

        var pageNumber = Math.Max(1, page ?? 1);
        var size = Math.Clamp(pageSize ?? 50, 1, 100);

        var query = _db.AuditLogs.AsNoTracking();

        if (from is { } fromDate)
        {
            query = query.Where(a => a.CreatedAtUtc >= fromDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
        }

        if (to is { } toDate)
        {
            var end = toDate.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            query = query.Where(a => a.CreatedAtUtc < end);
        }

        if (userId is { } id)
        {
            query = query.Where(a => a.UserId == id);
        }

        // The managers' cashier log: only actions done by users with this role (e.g. Cashier).
        if (!string.IsNullOrWhiteSpace(role) && Enum.TryParse<Role>(role.Trim(), ignoreCase: true, out var parsedRole))
        {
            var roleUserIds = _db.Users.Where(u => u.Role == parsedRole).Select(u => u.Id);
            query = query.Where(a => a.UserId != null && roleUserIds.Contains(a.UserId.Value));
        }

        if (!string.IsNullOrWhiteSpace(type))
        {
            var action = type.Trim();
            query = query.Where(a => a.Action == action);
        }

        var total = await query.CountAsync(cancellationToken);

        var logs = await query
            .OrderByDescending(a => a.CreatedAtUtc)
            .Skip((pageNumber - 1) * size)
            .Take(size)
            .ToListAsync(cancellationToken);

        var userIds = logs.Where(l => l.UserId is not null).Select(l => l.UserId!.Value).Distinct().ToList();
        var names = await _db.Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .Select(u => new { u.Id, u.FullName })
            .ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);

        var items = logs
            .Select(l => new AuditLogDto(
                l.Id,
                l.CreatedAtUtc,
                l.UserId,
                l.UserId is { } uid && names.TryGetValue(uid, out var name) ? name : null,
                l.Action,
                l.EntityType,
                l.EntityId,
                l.DetailsJson))
            .ToList();

        return new AuditLogPage(items, pageNumber, size, total);
    }

    private async Task<Workspace> LoadWorkspaceAsync(CancellationToken cancellationToken) =>
        await _db.Workspaces
            .FirstOrDefaultAsync(w => w.Id == (_currentUser.WorkspaceId ?? Guid.Empty), cancellationToken)
        ?? throw new NotFoundAppException("The workspace was not found.");

    private static (DateTime StartUtc, DateTime EndUtc) ToUtcRange(DateOnly from, DateOnly to)
    {
        var startLocal = from.ToDateTime(TimeOnly.MinValue);
        var endLocal = to.AddDays(1).ToDateTime(TimeOnly.MinValue);
        return (
            TimeZoneInfo.ConvertTimeToUtc(startLocal, TimeZoneInfo.Local),
            TimeZoneInfo.ConvertTimeToUtc(endLocal, TimeZoneInfo.Local));
    }

    private static ValidationAppException FieldError(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = [message] });
}
