using FinanceApp.Application.Abstractions;
using FinanceApp.Application.Common;
using FinanceApp.Application.Dtos.Stock;
using FinanceApp.Domain.Common;
using FinanceApp.Domain.Entities;
using FinanceApp.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace FinanceApp.Application.Services;

/// <summary>FR-IN-1..5 / API-17..19: stock-in documents, their movements and their void.</summary>
public sealed class StockInService
{
    private const string NumberPrefix = "IN";
    private const int DefaultPageSize = 25;
    private const int MaxPageSize = 100;

    private readonly IAppDbContext _db;
    private readonly ICurrentUser _currentUser;
    private readonly IDateTimeProvider _clock;
    private readonly IAuditService _audit;
    private readonly IMessageLocalizer _messages;

    public StockInService(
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

    /// <summary>
    /// API-17. Runs inside one transaction (Section 8): quantities, movements, optional purchase-price
    /// update and the audit row commit together or not at all.
    /// </summary>
    public async Task<StockInDto> CreateAsync(CreateStockInRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Lines is null || request.Lines.Count == 0)
        {
            throw FieldError("lines", _messages.Get("STOCK_IN_LINES_REQUIRED", _currentUser.Language));
        }

        await using var transaction = await _db.BeginTransactionAsync(cancellationToken);

        try
        {
            var ids = request.Lines.Select(l => l.StockItemId).Distinct().ToList();
            var items = await _db.StockItems
                .Where(i => ids.Contains(i.Id))
                .ToDictionaryAsync(i => i.Id, cancellationToken);

            var now = _clock.UtcNow;
            var document = new StockInDocument
            {
                WorkspaceId = _currentUser.WorkspaceId ?? Guid.Empty,
                Number = await NextNumberAsync(cancellationToken),
                DateUtc = request.DateUtc?.ToUniversalTime() ?? now,
                SupplierName = string.IsNullOrWhiteSpace(request.SupplierName) ? null : request.SupplierName.Trim(),
                Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
                Status = DocumentStatus.Posted,
            };

            foreach (var line in request.Lines)
            {
                if (line.Quantity <= 0)
                {
                    throw FieldError("lines", _messages.Get("QUANTITY_POSITIVE", _currentUser.Language));
                }

                if (!items.TryGetValue(line.StockItemId, out var item))
                {
                    throw new NotFoundAppException("A line references an unknown stock item.");
                }

                if (item.IsArchived)
                {
                    throw FieldError("lines", _messages.Get("STOCK_ITEM_ARCHIVED", _currentUser.Language));
                }

                var unitCost = line.UnitCost ?? item.PurchasePrice;
                if (unitCost < 0)
                {
                    throw FieldError("lines", _messages.Get("VALUE_NOT_NEGATIVE", _currentUser.Language));
                }

                item.Increase(line.Quantity);

                // BR-2: the movement stores its own name/code snapshot.
                var snapshotName = item.DisplayName(_currentUser.Language);

                document.Lines.Add(new StockInLine
                {
                    StockInDocumentId = document.Id,
                    StockItemId = item.Id,
                    Quantity = line.Quantity,
                    UnitCost = unitCost,
                    ItemCode = item.Code,
                    ItemName = snapshotName,
                });

                _db.StockMovements.Add(new StockMovement
                {
                    WorkspaceId = document.WorkspaceId,
                    DocumentType = StockDocumentType.StockIn,
                    DocumentId = document.Id,
                    StockItemId = item.Id,
                    ItemCode = item.Code,
                    ItemName = snapshotName,
                    Direction = MovementDirection.In,
                    Quantity = line.Quantity,
                    UnitPrice = unitCost,
                    LineTotal = decimal.Round(line.Quantity * unitCost, 2, MidpointRounding.AwayFromZero),
                    DateUtc = document.DateUtc,
                });

                // FR-IN-5: optional update of the item's purchase price.
                if (request.UpdatePurchasePrice && unitCost != item.PurchasePrice)
                {
                    var history = new StockPriceHistory
                    {
                        WorkspaceId = document.WorkspaceId,
                        StockItemId = item.Id,
                        OldPurchasePrice = item.PurchasePrice,
                        NewPurchasePrice = unitCost,
                        OldSalePrice = item.SalePrice,
                        NewSalePrice = item.SalePrice,
                        ChangedBy = _currentUser.UserId ?? Guid.Empty,
                        ChangedAtUtc = now,
                    };

                    _db.StockPriceHistories.Add(history);
                    item.PurchasePrice = unitCost;
                }
            }

            document.RecalculateTotal();
            _db.StockInDocuments.Add(document);

            _audit.Write(AuditActions.StockIn, nameof(StockInDocument), document.Id, new
            {
                number = document.Number,
                totalCost = document.TotalCost,
                lines = document.Lines.Count,
            });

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

    /// <summary>API-18: paged documents with their lines.</summary>
    public async Task<PagedResult<StockInDto>> ListAsync(
        string? search,
        int? page,
        int? pageSize,
        CancellationToken cancellationToken = default)
    {
        var pageNumber = Math.Max(1, page ?? 1);
        var size = Math.Clamp(pageSize ?? DefaultPageSize, 1, MaxPageSize);

        var query = _db.StockInDocuments.AsNoTracking().Include(d => d.Lines).AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(d =>
                d.Number.ToLower().Contains(term) ||
                (d.SupplierName != null && d.SupplierName.ToLower().Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var documents = await query
            .OrderByDescending(d => d.DateUtc)
            .Skip((pageNumber - 1) * size)
            .Take(size)
            .ToListAsync(cancellationToken);

        return new PagedResult<StockInDto>(documents.Select(ToDto).ToList(), pageNumber, size, total);
    }

    public async Task<StockInDto> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        ToDto(await FindAsync(id, cancellationToken));

    /// <summary>API-19 / BR-3: voiding reverses the quantities and writes reversing movements (Admin only).</summary>
    public async Task<StockInDto> VoidAsync(Guid id, CancellationToken cancellationToken = default)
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

                // Reversal can fail when the goods were already sold; BR-1 forbids negative stock.
                item.Decrease(line.Quantity);

                _db.StockMovements.Add(new StockMovement
                {
                    WorkspaceId = document.WorkspaceId,
                    DocumentType = StockDocumentType.Void,
                    DocumentId = document.Id,
                    StockItemId = item.Id,
                    ItemCode = line.ItemCode,
                    ItemName = line.ItemName,
                    Direction = MovementDirection.Out,
                    Quantity = line.Quantity,
                    UnitPrice = line.UnitCost,
                    LineTotal = decimal.Round(line.Quantity * line.UnitCost, 2, MidpointRounding.AwayFromZero),
                    DateUtc = _clock.UtcNow,
                });
            }

            document.Void();
            _audit.Write(AuditActions.Void, nameof(StockInDocument), document.Id, new { number = document.Number });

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

    private async Task<StockInDocument> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await _db.StockInDocuments
            .Include(d => d.Lines)
            .FirstOrDefaultAsync(d => d.Id == id, cancellationToken)
        ?? throw new NotFoundAppException("The stock-in document was not found.");

    /// <summary>FR-IN-1: sequential per workspace, for example IN-000001.</summary>
    private async Task<string> NextNumberAsync(CancellationToken cancellationToken)
    {
        var last = await _db.StockInDocuments
            .IgnoreQueryFilters()
            .Where(d => d.WorkspaceId == (_currentUser.WorkspaceId ?? Guid.Empty) && d.Number.StartsWith(NumberPrefix + "-"))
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

    public static StockInDto ToDto(StockInDocument document) =>
        new(
            document.Id,
            document.Number,
            document.DateUtc,
            document.SupplierName,
            document.Notes,
            document.TotalCost,
            document.Status.ToString(),
            document.Lines
                .OrderBy(l => l.Id)
                .Select(l => new StockInLineDto(l.Id, l.StockItemId, l.ItemCode, l.ItemName, l.Quantity, l.UnitCost, l.LineTotal))
                .ToList());
}
