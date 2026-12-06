using FinanceApp.Application.Abstractions;
using FinanceApp.Application.Common;
using FinanceApp.Application.Dtos.Sales;
using FinanceApp.Domain.Common;
using FinanceApp.Domain.Entities;
using FinanceApp.Domain.Enums;
using FinanceApp.Domain.Services;
using Microsoft.EntityFrameworkCore;

namespace FinanceApp.Application.Services;

/// <summary>
/// FR-OUT-1..6 / API-20..22. Posting a sale is one transaction: stock, movements, ledger, schedule and
/// audit commit together (Section 8).
/// </summary>
public sealed class SalesService
{
    private const string NumberPrefix = "SL";
    private const int DefaultPageSize = 25;
    private const int MaxPageSize = 100;
    private const int MaxInstallments = 60;

    private readonly IAppDbContext _db;
    private readonly ICurrentUser _currentUser;
    private readonly IDateTimeProvider _clock;
    private readonly IAuditService _audit;
    private readonly IMessageLocalizer _messages;

    public SalesService(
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

    /// <summary>API-20: post a sale, decrease stock, debit the client and generate the payment schedule.</summary>
    public async Task<SaleDto> PostAsync(
        CreateSaleRequest request,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Lines is null || request.Lines.Count == 0)
        {
            throw FieldError("lines", _messages.Get("SALE_LINES_REQUIRED", _currentUser.Language));
        }

        // Section 11: a replay of the same key returns the document that was already posted.
        if (await TryReplayAsync(idempotencyKey, "sales", cancellationToken) is { } replayed)
        {
            return replayed;
        }

        await using var transaction = await _db.BeginTransactionAsync(cancellationToken);

        try
        {
            // A cashier sells only inside an open shift, so the income lands on a shift report.
            if (_currentUser.Role == Role.Cashier
                && !await _db.Shifts.AnyAsync(s => s.UserId == _currentUser.UserId && s.ClosedAtUtc == null, cancellationToken))
            {
                throw new DomainRuleException(
                    ErrorCodes.ShiftNotOpen,
                    _messages.Get(ErrorCodes.ShiftNotOpen, _currentUser.Language));
            }

            if (PermissionRules.MustNameCustomer(_currentUser.Role) && (request.ClientId is null || request.ClientId == Guid.Empty))
            {
                throw new DomainRuleException(
                    ErrorCodes.CustomerRequired,
                    _messages.Get(ErrorCodes.CustomerRequired, _currentUser.Language));
            }

            // Cashier mode: no client means the built-in walk-in (cash) customer of the workspace.
            var client = request.ClientId is { } clientId && clientId != Guid.Empty
                ? await _db.Clients.FirstOrDefaultAsync(c => c.Id == clientId, cancellationToken)
                  ?? throw new NotFoundAppException("The client was not found.")
                : await GetOrCreateWalkInClientAsync(cancellationToken);

            var itemIds = request.Lines.Select(l => l.StockItemId).Distinct().ToList();
            var items = await _db.StockItems
                .Where(i => itemIds.Contains(i.Id))
                .ToDictionaryAsync(i => i.Id, cancellationToken);

            var settings = await LoadSettingsAsync(cancellationToken);
            var now = _clock.UtcNow;

            var document = new SaleDocument
            {
                WorkspaceId = _currentUser.WorkspaceId ?? Guid.Empty,
                Number = await NextNumberAsync(cancellationToken),
                DateUtc = request.DateUtc?.ToUniversalTime() ?? now,
                ClientId = client.Id,
                Discount = request.Discount,
                PaidNow = request.PaidNow,
                PaymentMethod = request.PaymentMethod,
                Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
                Status = DocumentStatus.Posted,
            };

            var quantities = new Dictionary<Guid, decimal>();

            foreach (var line in request.Lines)
            {
                if (!items.TryGetValue(line.StockItemId, out var item))
                {
                    throw new NotFoundAppException("A line references an unknown stock item.");
                }

                if (line.Quantity <= 0)
                {
                    throw FieldError("lines", _messages.Get("QUANTITY_POSITIVE", _currentUser.Language));
                }

                var unitPrice = line.UnitPrice ?? item.SalePrice;
                if (unitPrice < 0)
                {
                    throw FieldError("lines", _messages.Get("VALUE_NOT_NEGATIVE", _currentUser.Language));
                }

                // FR-OUT-2: Staff may only override when the workspace allows it.
                if (line.UnitPrice is { } explicitPrice
                    && explicitPrice != item.SalePrice
                    && !PermissionRules.CanOverridePrice(_currentUser.Role, settings.AllowStaffPriceOverride))
                {
                    throw new ForbiddenAppException("Changing the unit price is not allowed for this role.");
                }

                document.Lines.Add(new SaleLine
                {
                    SaleDocumentId = document.Id,
                    StockItemId = item.Id,
                    Quantity = line.Quantity,
                    UnitPrice = unitPrice,
                    ItemCode = item.Code,
                    ItemName = item.DisplayName(_currentUser.Language),
                });

                quantities[item.Id] = quantities.GetValueOrDefault(item.Id) + line.Quantity;
            }

            if (request.PaidNow < 0)
            {
                throw FieldError("paidNow", _messages.Get("VALUE_NOT_NEGATIVE", _currentUser.Language));
            }

            // BR-4 (discount <= subtotal) is enforced by the domain, raising 422.
            document.Recalculate();

            // A walk-in customer cannot owe money: there is nobody to collect it from.
            if (client.IsWalkIn && document.Remaining > 0)
            {
                throw new DomainRuleException(
                    ErrorCodes.WalkInMustPayInFull,
                    _messages.Get(ErrorCodes.WalkInMustPayInFull, _currentUser.Language));
            }

            if (request.AmountTendered is { } tendered && tendered < document.PaidNow)
            {
                throw FieldError("amountTendered", _messages.Get("VALUE_NOT_NEGATIVE", _currentUser.Language));
            }

            // BR-1/FR-OUT-6: validate the aggregate per item before mutating anything.
            foreach (var (itemId, quantity) in quantities)
            {
                var item = items[itemId];
                if (quantity > item.QuantityOnHand)
                {
                    item.Decrease(quantity); // throws STOCK_INSUFFICIENT with details
                }
            }

            foreach (var (itemId, quantity) in quantities)
            {
                var item = items[itemId];
                item.Decrease(quantity);

                _db.StockMovements.Add(new StockMovement
                {
                    WorkspaceId = document.WorkspaceId,
                    DocumentType = StockDocumentType.Sale,
                    DocumentId = document.Id,
                    StockItemId = item.Id,
                    ItemCode = item.Code,
                    ItemName = item.DisplayName(_currentUser.Language),
                    Direction = MovementDirection.Out,
                    Quantity = quantity,
                    UnitPrice = document.Lines.First(l => l.StockItemId == itemId).UnitPrice,
                    LineTotal = decimal.Round(quantity * document.Lines.First(l => l.StockItemId == itemId).UnitPrice, 2, MidpointRounding.AwayFromZero),
                    DateUtc = document.DateUtc,
                });
            }

            // BR-5: debit the full total, then credit whatever was paid now.
            await LedgerWriter.AddAsync(
                _db, _clock, _currentUser, client.Id, LedgerType.Sale, nameof(SaleDocument), document.Id,
                document.Number, "Sale", document.Total, 0m, cancellationToken);

            if (document.PaidNow > 0)
            {
                await LedgerWriter.AddAsync(
                    _db, _clock, _currentUser, client.Id, LedgerType.Sale, nameof(SaleDocument), document.Id,
                    document.Number, "Paid with sale", 0m, document.PaidNow, cancellationToken);
            }

            if (document.Remaining > 0)
            {
                AddSchedule(document, request.Plan);
            }

            _db.SaleDocuments.Add(document);

            if (!string.IsNullOrWhiteSpace(idempotencyKey))
            {
                _db.IdempotencyRecords.Add(new IdempotencyRecord
                {
                    WorkspaceId = document.WorkspaceId,
                    Key = idempotencyKey.Trim(),
                    Endpoint = "sales",
                    ResourceId = document.Id,
                });
            }

            _audit.Write(AuditActions.Sale, nameof(SaleDocument), document.Id, new
            {
                number = document.Number,
                total = document.Total,
                paidNow = document.PaidNow,
                remaining = document.Remaining,
                paymentMethod = document.PaymentMethod.ToString(),
            });

            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            var posted = ToDto(document, client);
            if (request.AmountTendered is { } amountTendered)
            {
                posted = posted with { AmountTendered = amountTendered, ChangeDue = amountTendered - document.PaidNow };
            }

            return posted;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    /// <summary>API-21: paged sales, newest first, filtered by client.</summary>
    public async Task<SalePage> ListAsync(
        Guid? clientId,
        int? page,
        int? pageSize,
        CancellationToken cancellationToken = default)
    {
        var pageNumber = Math.Max(1, page ?? 1);
        var size = Math.Clamp(pageSize ?? DefaultPageSize, 1, MaxPageSize);

        var query = _db.SaleDocuments
            .AsNoTracking()
            .Include(d => d.Lines)
            .Include(d => d.ScheduleItems)
            .AsQueryable();

        if (clientId is { } id)
        {
            query = query.Where(d => d.ClientId == id);
        }

        var total = await query.CountAsync(cancellationToken);
        var documents = await query
            .OrderByDescending(d => d.DateUtc)
            .Skip((pageNumber - 1) * size)
            .Take(size)
            .ToListAsync(cancellationToken);

        var clientIds = documents.Select(d => d.ClientId).Distinct().ToList();
        var clients = await _db.Clients.AsNoTracking()
            .Where(c => clientIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, cancellationToken);

        return new SalePage(
            documents.Select(d => ToDto(d, clients.GetValueOrDefault(d.ClientId))).ToList(),
            pageNumber,
            size,
            total);
    }

    /// <summary>API-21.</summary>
    public async Task<SaleDto> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var document = await FindAsync(id, cancellationToken);
        var client = await _db.Clients.AsNoTracking().FirstOrDefaultAsync(c => c.Id == document.ClientId, cancellationToken);
        return ToDto(document, client);
    }

    /// <summary>API-22 / BR-3: void a sale, restore stock, reverse the ledger and drop the schedule (Admin).</summary>
    public async Task<SaleDto> VoidAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (!PermissionRules.CanVoidTransactions(_currentUser.Role))
        {
            throw new ForbiddenAppException();
        }

        await using var transaction = await _db.BeginTransactionAsync(cancellationToken);

        try
        {
            var document = await FindAsync(id, cancellationToken);

            if (document.Status == DocumentStatus.Voided)
            {
                throw new DomainRuleException(ErrorCodes.DocumentAlreadyVoided, "This document is already voided.");
            }

            var itemIds = document.Lines.Select(l => l.StockItemId).Distinct().ToList();
            var items = await _db.StockItems
                .Where(i => itemIds.Contains(i.Id))
                .ToDictionaryAsync(i => i.Id, cancellationToken);

            foreach (var line in document.Lines)
            {
                if (!items.TryGetValue(line.StockItemId, out var item))
                {
                    continue;
                }

                item.Increase(line.Quantity);

                _db.StockMovements.Add(new StockMovement
                {
                    WorkspaceId = document.WorkspaceId,
                    DocumentType = StockDocumentType.Void,
                    DocumentId = document.Id,
                    StockItemId = item.Id,
                    ItemCode = line.ItemCode,
                    ItemName = line.ItemName,
                    Direction = MovementDirection.In,
                    Quantity = line.Quantity,
                    UnitPrice = line.UnitPrice,
                    LineTotal = line.LineTotal,
                    DateUtc = _clock.UtcNow,
                });
            }

            // Acceptance criterion 4: the ledger gets a reversing credit of the document total.
            await LedgerWriter.AddAsync(
                _db, _clock, _currentUser, document.ClientId, LedgerType.Void, nameof(SaleDocument), document.Id,
                document.Number, $"Void of {document.Number}", 0m, document.Total, cancellationToken);

            if (document.ScheduleItems.Count > 0)
            {
                var scheduleIds = document.ScheduleItems.Select(s => s.Id).ToList();
                var allocations = await _db.PaymentAllocations
                    .Where(a => scheduleIds.Contains(a.ScheduleItemId))
                    .ToListAsync(cancellationToken);

                if (allocations.Count > 0)
                {
                    _db.PaymentAllocations.RemoveRange(allocations);
                }

                _db.ScheduleItems.RemoveRange(document.ScheduleItems);
            }

            document.Void();
            _audit.Write(AuditActions.Void, nameof(SaleDocument), document.Id, new { number = document.Number });

            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return ToDto(document);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    /// <summary>FR-OUT-4 / BR-6: single due date or generated instalments.</summary>
    private void AddSchedule(SaleDocument document, InstallmentPlanRequest? plan)
    {
        var language = _currentUser.Language;

        if (plan is null || string.IsNullOrWhiteSpace(plan.Type))
        {
            throw FieldError("plan", _messages.Get("INVALID_INSTALLMENT_PLAN", language));
        }

        var type = plan.Type.Trim().ToLowerInvariant();

        if (type == "single")
        {
            var due = plan.FirstDueDate ?? _clock.TodayLocal.AddDays(30);
            document.ScheduleItems.Add(new PaymentScheduleItem
            {
                WorkspaceId = document.WorkspaceId,
                ClientId = document.ClientId,
                SaleDocumentId = document.Id,
                InstallmentNo = 1,
                DueDate = due,
                Amount = document.Remaining,
            });

            return;
        }

        if (type != "installments")
        {
            throw FieldError("plan", _messages.Get("INVALID_INSTALLMENT_PLAN", language));
        }

        var count = plan.Count ?? 0;
        if (count is < 1 or > MaxInstallments)
        {
            throw FieldError("plan", _messages.Get("INVALID_INSTALLMENT_PLAN", language));
        }

        var firstDue = plan.FirstDueDate ?? _clock.TodayLocal.AddDays(30);
        var interval = string.IsNullOrWhiteSpace(plan.Interval) ? "monthly" : plan.Interval;

        foreach (var installment in ScheduleBuilder.Build(document.Remaining, count, firstDue, interval))
        {
            document.ScheduleItems.Add(new PaymentScheduleItem
            {
                WorkspaceId = document.WorkspaceId,
                ClientId = document.ClientId,
                SaleDocumentId = document.Id,
                InstallmentNo = installment.InstallmentNo,
                DueDate = installment.DueDate,
                Amount = installment.Amount,
            });
        }
    }

    private async Task<SaleDto?> TryReplayAsync(string? key, string endpoint, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return null;
        }

        var record = await _db.IdempotencyRecords
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Key == key.Trim() && r.Endpoint == endpoint, cancellationToken);

        if (record is null)
        {
            return null;
        }

        var existing = await _db.SaleDocuments
            .AsNoTracking()
            .Include(d => d.Lines)
            .Include(d => d.ScheduleItems)
            .FirstOrDefaultAsync(d => d.Id == record.ResourceId, cancellationToken);

        return existing is null ? null : ToDto(existing);
    }

    /// <summary>The workspace's built-in cash customer, created the first time the cashier sells.</summary>
    private async Task<Client> GetOrCreateWalkInClientAsync(CancellationToken cancellationToken)
    {
        var existing = await _db.Clients.FirstOrDefaultAsync(c => c.IsWalkIn, cancellationToken);
        if (existing is not null)
        {
            return existing;
        }

        var walkIn = new Client
        {
            WorkspaceId = _currentUser.WorkspaceId ?? Guid.Empty,
            Name = _currentUser.Language == "ar" ? "عميل نقدي" : "Cash customer",
            Phone = Client.WalkInPhone,
            IsWalkIn = true,
        };

        _db.Clients.Add(walkIn);
        return walkIn;
    }

    private async Task<WorkspaceSettings> LoadSettingsAsync(CancellationToken cancellationToken)
    {
        var workspace = await _db.Workspaces
            .AsNoTracking()
            .FirstOrDefaultAsync(w => w.Id == (_currentUser.WorkspaceId ?? Guid.Empty), cancellationToken);

        return workspace?.GetSettings() ?? new WorkspaceSettings();
    }

    private async Task<SaleDocument> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await _db.SaleDocuments
            .Include(d => d.Lines)
            .Include(d => d.ScheduleItems)
            .FirstOrDefaultAsync(d => d.Id == id, cancellationToken)
        ?? throw new NotFoundAppException("The sale was not found.");

    private async Task<string> NextNumberAsync(CancellationToken cancellationToken)
    {
        var workspaceId = _currentUser.WorkspaceId ?? Guid.Empty;
        var last = await _db.SaleDocuments
            .IgnoreQueryFilters()
            .Where(d => d.WorkspaceId == workspaceId && d.Number.StartsWith(NumberPrefix + "-"))
            .OrderByDescending(d => d.Number)
            .Select(d => d.Number)
            .FirstOrDefaultAsync(cancellationToken);

        var next = 1;
        if (last is not null && int.TryParse(last[(NumberPrefix.Length + 1)..], out var parsed))
        {
            next = parsed + 1;
        }

        return $"{NumberPrefix}-{next:D6}";
    }

    private ValidationAppException FieldError(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = [message] });

    public SaleDto ToDto(SaleDocument document) => ToDto(document, null);

    public SaleDto ToDto(SaleDocument document, Client? client)
    {
        var today = _clock.TodayLocal;

        return new SaleDto(
            document.Id,
            document.Number,
            document.DateUtc,
            document.ClientId,
            client?.Name,
            client?.IsWalkIn ?? false,
            document.Subtotal,
            document.Discount,
            document.Total,
            document.PaidNow,
            document.Remaining,
            document.PaymentMethod.ToString(),
            document.Notes,
            document.Status.ToString(),
            document.Lines
                .OrderBy(l => l.Id)
                .Select(l => new SaleLineDto(l.Id, l.StockItemId, l.ItemCode, l.ItemName, l.Quantity, l.UnitPrice, l.LineTotal))
                .ToList(),
            document.ScheduleItems
                .OrderBy(s => s.InstallmentNo)
                .Select(s => new ScheduleItemDto(
                    s.Id,
                    s.InstallmentNo,
                    s.DueDate,
                    s.Amount,
                    s.PaidAmount,
                    s.Outstanding,
                    s.Status(today).ToString()))
                .ToList());
    }
}
