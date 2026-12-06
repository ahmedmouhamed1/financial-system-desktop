using FinanceApp.Application.Abstractions;
using FinanceApp.Application.Common;
using FinanceApp.Application.Dtos.Clients;
using FinanceApp.Domain.Common;
using FinanceApp.Domain.Entities;
using FinanceApp.Domain.Enums;
using FinanceApp.Domain.Services;
using Microsoft.EntityFrameworkCore;

namespace FinanceApp.Application.Services;

/// <summary>FR-CLI-3..5 / API-25..29: the client profile, its ledger, schedule, payments and adjustments.</summary>
public sealed class ClientAccountService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUser _currentUser;
    private readonly IDateTimeProvider _clock;
    private readonly IAuditService _audit;
    private readonly IMessageLocalizer _messages;

    public ClientAccountService(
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

    /// <summary>API-25 / FR-CLI-3 tab 1.</summary>
    public async Task<ClientSummaryDto> GetSummaryAsync(Guid clientId, CancellationToken cancellationToken = default)
    {
        var client = await FindAsync(clientId, cancellationToken);
        var today = _clock.TodayLocal;

        var debits = await _db.LedgerEntries
            .Where(e => e.ClientId == clientId)
            .SumAsync(e => (decimal?)e.Debit, cancellationToken) ?? 0m;

        var credits = await _db.LedgerEntries
            .Where(e => e.ClientId == clientId)
            .SumAsync(e => (decimal?)e.Credit, cancellationToken) ?? 0m;

        var purchases = await _db.LedgerEntries
            .Where(e => e.ClientId == clientId && e.Type == LedgerType.Sale)
            .SumAsync(e => (decimal?)e.Debit, cancellationToken) ?? 0m;

        var paid = await _db.LedgerEntries
            .Where(e => e.ClientId == clientId && (e.Type == LedgerType.Payment || e.Type == LedgerType.Sale))
            .SumAsync(e => (decimal?)e.Credit, cancellationToken) ?? 0m;

        var outstanding = await _db.ScheduleItems
            .Where(s => s.ClientId == clientId && s.PaidAmount < s.Amount)
            .Select(s => new { s.DueDate, Outstanding = s.Amount - s.PaidAmount })
            .ToListAsync(cancellationToken);

        var next = outstanding.OrderBy(s => s.DueDate).FirstOrDefault();

        return new ClientSummaryDto(
            client.Id,
            client.Name,
            client.Phone,
            debits - credits,
            purchases,
            paid,
            next?.Outstanding ?? 0m,
            next?.DueDate,
            outstanding.Where(s => s.DueDate < today).Sum(s => s.Outstanding));
    }

    /// <summary>API-26 / FR-CLI-3 tab 2: chronological account log, newest first.</summary>
    public async Task<LedgerPage> GetLedgerAsync(
        Guid clientId,
        DateOnly? from,
        DateOnly? to,
        int? page,
        int? pageSize,
        CancellationToken cancellationToken = default)
    {
        await FindAsync(clientId, cancellationToken);

        var pageNumber = Math.Max(1, page ?? 1);
        var size = Math.Clamp(pageSize ?? 50, 1, 100);

        var query = _db.LedgerEntries.AsNoTracking().Where(e => e.ClientId == clientId);

        if (from is { } fromDate)
        {
            var fromUtc = fromDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            query = query.Where(e => e.DateUtc >= fromUtc);
        }

        if (to is { } toDate)
        {
            var toUtc = toDate.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            query = query.Where(e => e.DateUtc < toUtc);
        }

        var total = await query.CountAsync(cancellationToken);
        var entries = await query
            .OrderByDescending(e => e.Sequence)
            .ThenByDescending(e => e.DateUtc)
            .Skip((pageNumber - 1) * size)
            .Take(size)
            .ToListAsync(cancellationToken);

        // FR-CLI-3: sale rows list the items with their name and code snapshots.
        var saleIds = entries
            .Where(e => e.ReferenceId is not null && e.Type == LedgerType.Sale)
            .Select(e => e.ReferenceId!.Value)
            .Distinct()
            .ToList();

        var itemsByDocument = new Dictionary<Guid, List<string>>();
        if (saleIds.Count > 0)
        {
            var rows = await _db.StockMovements
                .AsNoTracking()
                .Where(m => saleIds.Contains(m.DocumentId) && m.DocumentType == StockDocumentType.Sale)
                .Select(m => new { m.DocumentId, Label = m.ItemName + " (" + m.ItemCode + ")" })
                .ToListAsync(cancellationToken);

            itemsByDocument = rows
                .GroupBy(x => x.DocumentId)
                .ToDictionary(g => g.Key, g => g.Select(x => x.Label).ToList());
        }

        var items = entries
            .Select(e => new LedgerEntryDto(
                e.Id,
                e.DateUtc,
                e.Type.ToString(),
                e.ReferenceNumber,
                e.Description,
                e.Debit,
                e.Credit,
                e.BalanceAfter,
                e.CreatedBy,
                e.ReferenceId is { } referenceId && itemsByDocument.TryGetValue(referenceId, out var labels)
                    ? labels
                    : []))
            .ToList();

        return new LedgerPage(items, pageNumber, size, total);
    }

    /// <summary>API-27 / FR-CLI-3 tab 3 with BR-8 status computed on read.</summary>
    public async Task<IReadOnlyList<ClientScheduleItemDto>> GetScheduleAsync(
        Guid clientId,
        CancellationToken cancellationToken = default)
    {
        await FindAsync(clientId, cancellationToken);
        var today = _clock.TodayLocal;

        var items = await _db.ScheduleItems
            .AsNoTracking()
            .Where(s => s.ClientId == clientId)
            .OrderBy(s => s.DueDate)
            .ThenBy(s => s.InstallmentNo)
            .ToListAsync(cancellationToken);

        return items
            .Select(s => new ClientScheduleItemDto(
                s.Id,
                s.SaleDocumentId,
                s.InstallmentNo,
                s.DueDate,
                s.Amount,
                s.PaidAmount,
                s.Outstanding,
                s.Status(today).ToString()))
            .ToList();
    }

    /// <summary>
    /// API-28 / FR-CLI-4 / BR-7: the payment is allocated to the oldest unpaid instalments first and
    /// creates a credit ledger entry; everything beyond the schedule stays as client credit.
    /// </summary>
    public async Task<PaymentDto> RecordPaymentAsync(
        Guid clientId,
        RecordPaymentRequest request,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        await FindAsync(clientId, cancellationToken);

        if (request.Amount <= 0)
        {
            throw FieldError("amount", _messages.Get("AMOUNT_POSITIVE", _currentUser.Language));
        }

        // Section 11: a retried payment returns the original document instead of charging twice.
        if (await TryReplayPaymentAsync(idempotencyKey, cancellationToken) is { } replayed)
        {
            return replayed;
        }

        await using var transaction = await _db.BeginTransactionAsync(cancellationToken);

        try
        {
            var installments = await _db.ScheduleItems
                .Where(s => s.ClientId == clientId)
                .OrderBy(s => s.DueDate)
                .ThenBy(s => s.InstallmentNo)
                .ToListAsync(cancellationToken);

            var outcome = InstallmentAllocator.Allocate(installments, request.Amount);

            var payment = new Payment
            {
                WorkspaceId = _currentUser.WorkspaceId ?? Guid.Empty,
                ClientId = clientId,
                DateUtc = request.DateUtc?.ToUniversalTime() ?? _clock.UtcNow,
                Number = await NextPaymentNumberAsync(cancellationToken),
                Amount = request.Amount,
                Method = request.Method,
                Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim(),
                Status = DocumentStatus.Posted,
            };

            foreach (var allocation in outcome.Applied)
            {
                payment.Allocations.Add(new PaymentAllocation
                {
                    WorkspaceId = payment.WorkspaceId,
                    PaymentId = payment.Id,
                    ScheduleItemId = allocation.ScheduleItemId,
                    Amount = allocation.Amount,
                });
            }

            _db.Payments.Add(payment);

            if (!string.IsNullOrWhiteSpace(idempotencyKey))
            {
                _db.IdempotencyRecords.Add(new IdempotencyRecord
                {
                    WorkspaceId = payment.WorkspaceId,
                    Key = idempotencyKey.Trim(),
                    Endpoint = "payments",
                    ResourceId = payment.Id,
                });
            }

            await LedgerWriter.AddAsync(
                _db, _clock, _currentUser, clientId, LedgerType.Payment, nameof(Payment), payment.Id,
                payment.Number, "Payment", 0m, request.Amount, cancellationToken);

            _audit.Write(AuditActions.Payment, nameof(Payment), payment.Id, new
            {
                amount = request.Amount,
                allocated = outcome.Allocated,
                credit = outcome.Leftover,
            });

            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return ToDto(payment);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    /// <summary>API-29 / FR-CLI-5: manual debit or credit, Admin only, reason required.</summary>
    public async Task<LedgerEntryDto> AddAdjustmentAsync(
        Guid clientId,
        AdjustmentRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!PermissionRules.CanManageUsers(_currentUser.Role))
        {
            throw new ForbiddenAppException();
        }

        ArgumentNullException.ThrowIfNull(request);
        await FindAsync(clientId, cancellationToken);

        if (request.Amount <= 0)
        {
            throw FieldError("amount", _messages.Get("AMOUNT_POSITIVE", _currentUser.Language));
        }

        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            throw FieldError("reason", _messages.Get("REASON_REQUIRED", _currentUser.Language));
        }

        var isCredit = request.Type.Trim().Equals("credit", StringComparison.OrdinalIgnoreCase);
        var isDebit = request.Type.Trim().Equals("debit", StringComparison.OrdinalIgnoreCase);

        if (!isCredit && !isDebit)
        {
            throw FieldError("type", _messages.Get("INVALID_ADJUSTMENT_TYPE", _currentUser.Language));
        }

        await using var transaction = await _db.BeginTransactionAsync(cancellationToken);

        try
        {
            var entry = await LedgerWriter.AddAsync(
                _db, _clock, _currentUser, clientId, LedgerType.Adjustment, "Adjustment", null, null,
                request.Reason.Trim(), isDebit ? request.Amount : 0m, isCredit ? request.Amount : 0m,
                cancellationToken);

            _audit.Write(AuditActions.Adjustment, nameof(ClientLedgerEntry), entry.Id, new
            {
                type = request.Type,
                amount = request.Amount,
                reason = request.Reason,
            });

            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return new LedgerEntryDto(
                entry.Id,
                entry.DateUtc,
                entry.Type.ToString(),
                entry.ReferenceNumber,
                entry.Description,
                entry.Debit,
                entry.Credit,
                entry.BalanceAfter,
                entry.CreatedBy,
                []);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private async Task<PaymentDto?> TryReplayPaymentAsync(string? key, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return null;
        }

        var record = await _db.IdempotencyRecords
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Key == key.Trim() && r.Endpoint == "payments", cancellationToken);

        if (record is null)
        {
            return null;
        }

        var existing = await _db.Payments
            .AsNoTracking()
            .Include(p => p.Allocations)
            .FirstOrDefaultAsync(p => p.Id == record.ResourceId, cancellationToken);

        return existing is null ? null : ToDto(existing);
    }

    private async Task<Client> FindAsync(Guid clientId, CancellationToken cancellationToken) =>
        await _db.Clients.FirstOrDefaultAsync(c => c.Id == clientId, cancellationToken)
        ?? throw new NotFoundAppException("The client was not found.");

    /// <summary>
    /// API-30: the statement as CSV. The document's phase 6 asks for PDF/XLSX; the Flutter client ships the
    /// `pdf` and `excel` packages (Section 2.2) and renders those, while the API offers the same data as CSV.
    /// </summary>
    public async Task<(string ClientName, string Csv)> BuildStatementCsvAsync(
        Guid clientId,
        CancellationToken cancellationToken = default)
    {
        var client = await FindAsync(clientId, cancellationToken);

        var entries = await _db.LedgerEntries
            .AsNoTracking()
            .Where(e => e.ClientId == clientId)
            .OrderBy(e => e.DateUtc)
            .ThenBy(e => e.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        var builder = new System.Text.StringBuilder();
        builder.AppendLine("Date,Type,Reference,Description,Debit,Credit,Balance");

        foreach (var entry in entries)
        {
            builder
                .Append(entry.DateUtc.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture)).Append(',')
                .Append(entry.Type).Append(',')
                .Append(Escape(entry.ReferenceNumber)).Append(',')
                .Append(Escape(entry.Description)).Append(',')
                .Append(entry.Debit.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)).Append(',')
                .Append(entry.Credit.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)).Append(',')
                .Append(entry.BalanceAfter.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture))
                .AppendLine();
        }

        var balance = entries.Sum(e => e.Debit - e.Credit);
        builder.AppendLine();
        builder.AppendLine($"Balance,,,,\"{balance:0.00}\",,");

        return (client.Name, builder.ToString());

        static string Escape(string? value) =>
            string.IsNullOrEmpty(value) ? string.Empty : "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }

    /// <summary>Next payment serial (PY-000001, PY-000002...) for this workspace.</summary>
    private async Task<string> NextPaymentNumberAsync(CancellationToken cancellationToken)
    {
        const string prefix = "PY-";
        var workspaceId = _currentUser.WorkspaceId ?? Guid.Empty;
        var last = await _db.Payments
            .IgnoreQueryFilters()
            .Where(p => p.WorkspaceId == workspaceId && p.Number != null && p.Number.StartsWith(prefix))
            .OrderByDescending(p => p.Number)
            .Select(p => p.Number)
            .FirstOrDefaultAsync(cancellationToken);

        var next = last is not null && int.TryParse(last[prefix.Length..], out var parsed) ? parsed + 1 : 1;
        return $"{prefix}{next:D6}";
    }

    private static PaymentDto ToDto(Payment payment) =>
        new(
            payment.Id,
            payment.Number,
            payment.ClientId,
            payment.DateUtc,
            payment.Amount,
            payment.Method.ToString(),
            payment.Note,
            payment.Status.ToString(),
            payment.Allocations.Select(a => new PaymentAllocationDto(a.ScheduleItemId, a.Amount)).ToList());

    private static ValidationAppException FieldError(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = [message] });
}
