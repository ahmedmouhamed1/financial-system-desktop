using FinanceApp.Application.Abstractions;
using FinanceApp.Application.Common;
using FinanceApp.Application.Dtos.Stock;
using FinanceApp.Domain.Common;
using FinanceApp.Domain.Entities;
using FinanceApp.Domain.Enums;
using FinanceApp.Domain.Services;
using Microsoft.EntityFrameworkCore;

namespace FinanceApp.Application.Services;

/// <summary>FR-STK-1..6 / API-12..16: catalog CRUD, search, archive and history.</summary>
public sealed class StockItemService
{
    private const int DefaultPageSize = 25;
    private const int MaxPageSize = 100;

    private readonly IAppDbContext _db;
    private readonly ICurrentUser _currentUser;
    private readonly IDateTimeProvider _clock;
    private readonly IAuditService _audit;
    private readonly IMessageLocalizer _messages;

    public StockItemService(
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

    /// <summary>API-12: search by name or code, filter, sort and page (FR-STK-3).</summary>
    public async Task<PagedResult<StockItemDto>> ListAsync(
        string? search,
        bool? lowStock,
        bool? archived,
        string? sort,
        int? page,
        int? pageSize,
        CancellationToken cancellationToken = default)
    {
        var pageNumber = Math.Max(1, page ?? 1);
        var size = Math.Clamp(pageSize ?? DefaultPageSize, 1, MaxPageSize);

        var query = _db.StockItems.AsNoTracking();

        var includeArchived = archived ?? false;
        query = query.Where(i => i.IsArchived == includeArchived);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(i =>
                i.Code.ToLower().Contains(term) ||
                (i.Barcode != null && i.Barcode.ToLower().Contains(term)) ||
                i.NameEn.ToLower().Contains(term) ||
                (i.NameAr != null && i.NameAr.Contains(term)));
        }

        if (lowStock == true)
        {
            query = query.Where(i => i.LowStockThreshold > 0 && i.QuantityOnHand <= i.LowStockThreshold);
        }

        query = sort switch
        {
            "code" => query.OrderBy(i => i.Code),
            "-code" => query.OrderByDescending(i => i.Code),
            "quantity" => query.OrderBy(i => i.QuantityOnHand),
            "-quantity" => query.OrderByDescending(i => i.QuantityOnHand),
            "-name" => query.OrderByDescending(i => i.NameEn),
            _ => query.OrderBy(i => i.NameEn),
        };

        var canSeeCost = PermissionRules.CanSeeCost(_currentUser.Role);
        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .Skip((pageNumber - 1) * size)
            .Take(size)
            .Select(i => new StockItemDto(
                i.Id,
                i.Code,
                i.Barcode,
                i.NameEn,
                i.NameAr,
                i.Unit,
                canSeeCost ? i.PurchasePrice : (decimal?)null,
                i.SalePrice,
                i.QuantityOnHand,
                i.LowStockThreshold,
                i.Category,
                i.Notes,
                i.IsArchived,
                i.LowStockThreshold > 0 && i.QuantityOnHand <= i.LowStockThreshold,
                i.RowVersion == null ? null : Convert.ToBase64String(i.RowVersion),
                i.Version))
            .ToListAsync(cancellationToken);

        return new PagedResult<StockItemDto>(items, pageNumber, size, total);
    }

    /// <summary>Screen S7: item, price history and recent movements in one call.</summary>
    public async Task<StockItemDetailDto> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var item = await FindAsync(id, cancellationToken);

        // Price history and movements carry cost prices, so a cashier sees the item only.
        if (!PermissionRules.CanSeeCost(_currentUser.Role))
        {
            return new StockItemDetailDto(ToDto(item), [], []);
        }

        var prices = await _db.StockPriceHistories
            .AsNoTracking()
            .Where(p => p.StockItemId == id)
            .OrderByDescending(p => p.ChangedAtUtc)
            .Take(50)
            .Select(p => new StockPriceHistoryDto(
                p.Id,
                p.OldPurchasePrice,
                p.NewPurchasePrice,
                p.OldSalePrice,
                p.NewSalePrice,
                p.ChangedBy,
                p.ChangedAtUtc))
            .ToListAsync(cancellationToken);

        var movements = await MovementsQuery(id).Take(50).ToListAsync(cancellationToken);

        return new StockItemDetailDto(ToDto(item), prices, movements);
    }

    /// <summary>API-13 / FR-STK-1.</summary>
    public async Task<StockItemDto> CreateAsync(CreateStockItemRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var code = StockItem.NormalizeCode(Required(request.Code, "code"));
        var nameEn = Required(request.NameEn, "nameEn");
        var unit = string.IsNullOrWhiteSpace(request.Unit) ? "piece" : request.Unit.Trim();

        if (request.PurchasePrice < 0 || request.SalePrice < 0 || request.LowStockThreshold < 0)
        {
            throw FieldError("purchasePrice", "Values cannot be negative.");
        }

        if (await _db.StockItems.AnyAsync(i => i.Code == code, cancellationToken))
        {
            throw new ConflictAppException(
                ErrorCodes.StockCodeDuplicate,
                _messages.Get(ErrorCodes.StockCodeDuplicate, _currentUser.Language),
                new { field = "code" });
        }

        var barcode = await ValidateBarcodeAsync(request.Barcode, null, cancellationToken);

        var item = new StockItem
        {
            WorkspaceId = _currentUser.WorkspaceId ?? Guid.Empty,
            Code = code,
            Barcode = barcode,
            NameEn = nameEn,
            NameAr = string.IsNullOrWhiteSpace(request.NameAr) ? null : request.NameAr.Trim(),
            Unit = unit,
            PurchasePrice = request.PurchasePrice,
            SalePrice = request.SalePrice,
            QuantityOnHand = 0m,
            LowStockThreshold = request.LowStockThreshold,
            Category = string.IsNullOrWhiteSpace(request.Category) ? null : request.Category.Trim(),
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
        };

        _db.StockItems.Add(item);
        await _db.SaveChangesAsync(cancellationToken);

        return ToDto(item);
    }

    /// <summary>API-14 / FR-STK-1, FR-STK-5: price edits require Admin and are recorded in the history.</summary>
    public async Task<StockItemDto> UpdateAsync(
        Guid id,
        UpdateStockItemRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var item = await FindAsync(id, cancellationToken);

        // BR-10: a stale form must not overwrite a newer edit; the caller retries.
        if (request.ExpectedVersion is { } expectedVersion && expectedVersion != item.Version)
        {
            throw new ConflictAppException(
                ErrorCodes.ConcurrencyConflict,
                _messages.Get(ErrorCodes.ConcurrencyConflict, _currentUser.Language),
                new { expected = expectedVersion, current = item.Version });
        }

        var purchaseChanged = request.PurchasePrice is { } purchase && purchase != item.PurchasePrice;
        var saleChanged = request.SalePrice is { } sale && sale != item.SalePrice;

        if ((purchaseChanged || saleChanged) && !PermissionRules.CanEditPrices(_currentUser.Role))
        {
            throw new ForbiddenAppException("Only an administrator can change prices.");
        }

        if (request.Code is not null)
        {
            var code = StockItem.NormalizeCode(Required(request.Code, "code"));
            if (code != item.Code && await _db.StockItems.AnyAsync(i => i.Code == code, cancellationToken))
            {
                throw new ConflictAppException(
                    ErrorCodes.StockCodeDuplicate,
                    _messages.Get(ErrorCodes.StockCodeDuplicate, _currentUser.Language),
                    new { field = "code" });
            }

            item.Code = code;
        }

        if (request.Barcode is not null)
        {
            item.Barcode = await ValidateBarcodeAsync(request.Barcode, item.Id, cancellationToken);
        }

        if (request.NameEn is not null)
        {
            item.NameEn = Required(request.NameEn, "nameEn");
        }

        if (request.NameAr is not null)
        {
            item.NameAr = string.IsNullOrWhiteSpace(request.NameAr) ? null : request.NameAr.Trim();
        }

        if (request.Unit is not null)
        {
            item.Unit = Required(request.Unit, "unit");
        }

        if (request.LowStockThreshold is { } threshold)
        {
            item.LowStockThreshold = Math.Max(0, threshold);
        }

        if (request.Category is not null)
        {
            item.Category = string.IsNullOrWhiteSpace(request.Category) ? null : request.Category.Trim();
        }

        if (request.Notes is not null)
        {
            item.Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        }

        if (purchaseChanged || saleChanged)
        {
            var history = new StockPriceHistory
            {
                WorkspaceId = item.WorkspaceId,
                StockItemId = item.Id,
                OldPurchasePrice = item.PurchasePrice,
                NewPurchasePrice = request.PurchasePrice ?? item.PurchasePrice,
                OldSalePrice = item.SalePrice,
                NewSalePrice = request.SalePrice ?? item.SalePrice,
                ChangedBy = _currentUser.UserId ?? Guid.Empty,
                ChangedAtUtc = _clock.UtcNow,
            };

            _db.StockPriceHistories.Add(history);
            _audit.Write(AuditActions.PriceChange, nameof(StockItem), item.Id, new
            {
                oldPurchase = history.OldPurchasePrice,
                newPurchase = history.NewPurchasePrice,
                oldSale = history.OldSalePrice,
                newSale = history.NewSalePrice,
            });

            if (request.PurchasePrice is { } newPurchase)
            {
                item.PurchasePrice = newPurchase;
            }

            if (request.SalePrice is { } newSale)
            {
                item.SalePrice = newSale;
            }
        }

        item.Version++;
        await _db.SaveChangesAsync(cancellationToken);
        return ToDto(item);
    }

    /// <summary>API-15 / FR-STK-6: items are archived, never deleted.</summary>
    public async Task<StockItemDto> ArchiveAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var item = await FindAsync(id, cancellationToken);
        item.IsArchived = true;
        item.Version++;
        await _db.SaveChangesAsync(cancellationToken);
        return ToDto(item);
    }

    /// <summary>API-16: movement history for one item (FR-STK-4).</summary>
    public async Task<IReadOnlyList<StockMovementDto>> GetMovementsAsync(
        Guid id,
        int? page,
        int? pageSize,
        CancellationToken cancellationToken = default)
    {
        await FindAsync(id, cancellationToken);

        var pageNumber = Math.Max(1, page ?? 1);
        var size = Math.Clamp(pageSize ?? DefaultPageSize, 1, MaxPageSize);

        return await MovementsQuery(id)
            .Skip((pageNumber - 1) * size)
            .Take(size)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Scanner lookup: exact match on the barcode, then on the item code (labels printed for items without
    /// a barcode encode the code as Code 128). Archived items are not sellable, so they are not returned.
    /// </summary>
    public async Task<StockItemDto> FindByBarcodeAsync(string barcode, CancellationToken cancellationToken = default)
    {
        var value = StockItem.NormalizeBarcode(barcode)
                    ?? throw new NotFoundAppException(
                        _messages.Get(ErrorCodes.BarcodeNotFound, _currentUser.Language), ErrorCodes.BarcodeNotFound);

        var item = await _db.StockItems.AsNoTracking()
                       .FirstOrDefaultAsync(i => !i.IsArchived && i.Barcode == value, cancellationToken);

        if (item is null)
        {
            var code = StockItem.NormalizeCode(value);
            item = await _db.StockItems.AsNoTracking()
                .FirstOrDefaultAsync(i => !i.IsArchived && i.Code == code, cancellationToken);
        }

        return item is null
            ? throw new NotFoundAppException(
                _messages.Get(ErrorCodes.BarcodeNotFound, _currentUser.Language), ErrorCodes.BarcodeNotFound)
            : ToDto(item);
    }

    /// <summary>Assigns the next free in-store EAN-13 to an item that has no barcode yet.</summary>
    public async Task<StockItemDto> GenerateBarcodeAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var item = await FindAsync(id, cancellationToken);
        if (item.Barcode is not null)
        {
            return ToDto(item);
        }

        item.Barcode = await NextInStoreBarcodeAsync(cancellationToken);
        item.Version++;
        await _db.SaveChangesAsync(cancellationToken);
        return ToDto(item);
    }

    /// <summary>The next in-store EAN-13 (prefix 20) after the highest one used in this workspace.</summary>
    public async Task<string> NextInStoreBarcodeAsync(CancellationToken cancellationToken = default)
    {
        var prefix = BarcodeRules.InStorePrefix;
        var used = await _db.StockItems.AsNoTracking()
            .Where(i => i.Barcode != null && i.Barcode.Length == 13 && i.Barcode.StartsWith(prefix))
            .Select(i => i.Barcode!)
            .ToListAsync(cancellationToken);

        var highest = used.Select(BarcodeRules.InStoreSequence).Max() ?? 0;
        return BarcodeRules.InStoreEan13(highest + 1);
    }

    private async Task<string?> ValidateBarcodeAsync(string? raw, Guid? currentItemId, CancellationToken cancellationToken)
    {
        var barcode = StockItem.NormalizeBarcode(raw);
        if (barcode is null)
        {
            return null;
        }

        if (barcode.Length > 64)
        {
            throw FieldError("barcode", "The barcode is too long.");
        }

        // Code 128 labels can only carry printable ASCII (letters, digits, - . / and similar).
        if (barcode.Any(c => c is < ' ' or > '~'))
        {
            throw FieldError("barcode", "Use English letters, digits and symbols such as - . / only.");
        }

        // A numeric code of a GS1 length must carry a valid check digit; a typo would otherwise never scan.
        if (barcode.All(char.IsAsciiDigit) && barcode.Length is 8 or 12 or 13 or 14 && !BarcodeRules.IsValidGs1(barcode))
        {
            throw FieldError("barcode", "The barcode check digit is not valid.");
        }

        if (await _db.StockItems.AnyAsync(i => i.Barcode == barcode && i.Id != currentItemId, cancellationToken))
        {
            throw new ConflictAppException(
                ErrorCodes.StockBarcodeDuplicate,
                _messages.Get(ErrorCodes.StockBarcodeDuplicate, _currentUser.Language),
                new { field = "barcode" });
        }

        return barcode;
    }

    private IQueryable<StockMovementDto> MovementsQuery(Guid itemId) =>
        _db.StockMovements
            .AsNoTracking()
            .Where(m => m.StockItemId == itemId)
            .OrderByDescending(m => m.DateUtc)
            .Select(m => new StockMovementDto(
                m.Id,
                m.DocumentType.ToString(),
                m.DocumentId,
                m.ItemCode,
                m.ItemName,
                m.Direction.ToString(),
                m.Quantity,
                m.UnitPrice,
                m.LineTotal,
                m.DateUtc));

    private async Task<StockItem> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await _db.StockItems.FirstOrDefaultAsync(i => i.Id == id, cancellationToken)
        ?? throw new NotFoundAppException("The stock item was not found.");

    private string Required(string? value, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw FieldError(field, _messages.Get("FIELD_REQUIRED", _currentUser.Language));
        }

        return value.Trim();
    }

    private static ValidationAppException FieldError(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = [message] });

    /// <summary>Cashiers get no purchase (cost) price: the field is left out of the JSON.</summary>
    public StockItemDto ToDto(StockItem item) =>
        new(
            item.Id,
            item.Code,
            item.Barcode,
            item.NameEn,
            item.NameAr,
            item.Unit,
            PermissionRules.CanSeeCost(_currentUser.Role) ? item.PurchasePrice : null,
            item.SalePrice,
            item.QuantityOnHand,
            item.LowStockThreshold,
            item.Category,
            item.Notes,
            item.IsArchived,
            item.IsLowStock,
            item.RowVersion == null ? null : Convert.ToBase64String(item.RowVersion),
            item.Version);
}
