using FinanceApp.Application.Abstractions;
using FinanceApp.Application.Common;
using FinanceApp.Application.Dtos.Shifts;
using FinanceApp.Domain.Common;
using FinanceApp.Domain.Entities;
using FinanceApp.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace FinanceApp.Application.Services;

/// <summary>
/// Cashier shifts: open with the drawer cash, see the shift income live (cash and bank transfer apart),
/// close with the counted cash. Income = money taken at sale time (PaidNow) plus customer payments recorded
/// by the same user while the shift was open, grouped by payment method.
/// </summary>
public sealed class ShiftService
{
    private const string NumberPrefix = "SH-";

    private readonly IAppDbContext _db;
    private readonly ICurrentUser _currentUser;
    private readonly IDateTimeProvider _clock;
    private readonly IAuditService _audit;
    private readonly IMessageLocalizer _messages;

    public ShiftService(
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

    private Guid UserId => _currentUser.UserId ?? throw new ForbiddenAppException();

    /// <summary>The caller's open shift with live totals, or null.</summary>
    public async Task<ShiftDto?> GetCurrentAsync(CancellationToken cancellationToken = default)
    {
        var shift = await FindOpenAsync(UserId, cancellationToken);
        return shift is null ? null : await ToDtoAsync(shift, cancellationToken);
    }

    public async Task<ShiftDto> OpenAsync(OpenShiftRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.OpeningCash < 0)
        {
            throw FieldError("openingCash", _messages.Get("VALUE_NOT_NEGATIVE", _currentUser.Language));
        }

        if (await FindOpenAsync(UserId, cancellationToken) is { } existing)
        {
            return await ToDtoAsync(existing, cancellationToken);
        }

        var shift = new Shift
        {
            WorkspaceId = _currentUser.WorkspaceId ?? Guid.Empty,
            Number = await NextNumberAsync(cancellationToken),
            UserId = UserId,
            OpenedAtUtc = _clock.UtcNow,
            OpeningCash = request.OpeningCash,
        };

        _db.Shifts.Add(shift);
        _audit.Write(AuditActions.ShiftOpened, nameof(Shift), shift.Id, new { number = shift.Number, openingCash = shift.OpeningCash });
        await _db.SaveChangesAsync(cancellationToken);
        return await ToDtoAsync(shift, cancellationToken);
    }

    public async Task<ShiftDto> CloseCurrentAsync(CloseShiftRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.CountedCash < 0)
        {
            throw FieldError("countedCash", _messages.Get("VALUE_NOT_NEGATIVE", _currentUser.Language));
        }

        var shift = await FindOpenAsync(UserId, cancellationToken)
                    ?? throw new DomainRuleException(
                        ErrorCodes.ShiftNotOpen,
                        _messages.Get(ErrorCodes.ShiftNotOpen, _currentUser.Language));

        var now = _clock.UtcNow;
        var totals = await TotalsAsync(shift.UserId, shift.OpenedAtUtc, now, cancellationToken);
        shift.ClosedAtUtc = now;
        shift.CountedCash = request.CountedCash;
        shift.CashTotal = totals.Cash;
        shift.TransferTotal = totals.Transfer;
        shift.OtherTotal = totals.Other;
        shift.SalesCount = totals.SalesCount;
        shift.Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();

        var dto = await ToDtoAsync(shift, cancellationToken);
        _audit.Write(AuditActions.ShiftClosed, nameof(Shift), shift.Id, new
        {
            number = shift.Number,
            cash = dto.CashTotal,
            transfer = dto.TransferTotal,
            total = dto.TotalIncome,
            expectedCash = dto.ExpectedCash,
            countedCash = dto.CountedCash,
            difference = dto.CashDifference,
        });
        await _db.SaveChangesAsync(cancellationToken);
        return dto;
    }

    /// <summary>Managers: shifts of everyone (or one user), newest first.</summary>
    public async Task<ShiftPage> ListAsync(
        Guid? userId,
        DateOnly? from,
        DateOnly? to,
        int? page,
        int? pageSize,
        CancellationToken cancellationToken = default)
    {
        if (!PermissionRules.CanManageUsers(_currentUser.Role))
        {
            throw new ForbiddenAppException();
        }

        var pageNumber = Math.Max(1, page ?? 1);
        var size = Math.Clamp(pageSize ?? 50, 1, 100);
        var query = _db.Shifts.AsNoTracking();
        if (userId is { } id)
        {
            query = query.Where(s => s.UserId == id);
        }

        if (from is { } fromDate)
        {
            var start = fromDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            query = query.Where(s => s.OpenedAtUtc >= start);
        }

        if (to is { } toDate)
        {
            var end = toDate.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            query = query.Where(s => s.OpenedAtUtc < end);
        }

        var total = await query.CountAsync(cancellationToken);
        var shifts = await query
            .OrderByDescending(s => s.OpenedAtUtc)
            .Skip((pageNumber - 1) * size)
            .Take(size)
            .ToListAsync(cancellationToken);

        var items = new List<ShiftDto>(shifts.Count);
        foreach (var shift in shifts)
        {
            items.Add(await ToDtoAsync(shift, cancellationToken));
        }

        return new ShiftPage(items, pageNumber, size, total);
    }

    /// <summary>Cashiers must open a shift before selling.</summary>
    public async Task EnsureOpenForCashierAsync(CancellationToken cancellationToken = default)
    {
        if (_currentUser.Role == Role.Cashier && await FindOpenAsync(UserId, cancellationToken) is null)
        {
            throw new DomainRuleException(
                ErrorCodes.ShiftNotOpen,
                _messages.Get(ErrorCodes.ShiftNotOpen, _currentUser.Language));
        }
    }

    private Task<Shift?> FindOpenAsync(Guid userId, CancellationToken cancellationToken) =>
        _db.Shifts.FirstOrDefaultAsync(s => s.UserId == userId && s.ClosedAtUtc == null, cancellationToken);

    private sealed record Totals(decimal Cash, decimal Transfer, decimal Other, int SalesCount);

    private async Task<Totals> TotalsAsync(Guid userId, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken)
    {
        var sales = await _db.SaleDocuments.AsNoTracking()
            .Where(d => d.CreatedBy == userId && d.Status != DocumentStatus.Voided
                        && d.CreatedAtUtc >= fromUtc && d.CreatedAtUtc <= toUtc)
            .Select(d => new { d.PaymentMethod, d.PaidNow })
            .ToListAsync(cancellationToken);

        var payments = await _db.Payments.AsNoTracking()
            .Where(p => p.CreatedBy == userId && p.Status != DocumentStatus.Voided
                        && p.CreatedAtUtc >= fromUtc && p.CreatedAtUtc <= toUtc)
            .Select(p => new { p.Method, p.Amount })
            .ToListAsync(cancellationToken);

        decimal Sum(PaymentMethod method) =>
            sales.Where(s => s.PaymentMethod == method).Sum(s => s.PaidNow)
            + payments.Where(p => p.Method == method).Sum(p => p.Amount);

        return new Totals(Sum(PaymentMethod.Cash), Sum(PaymentMethod.Transfer), Sum(PaymentMethod.Other), sales.Count);
    }

    private async Task<ShiftDto> ToDtoAsync(Shift shift, CancellationToken cancellationToken)
    {
        var totals = shift.IsOpen
            ? await TotalsAsync(shift.UserId, shift.OpenedAtUtc, _clock.UtcNow, cancellationToken)
            : new Totals(shift.CashTotal, shift.TransferTotal, shift.OtherTotal, shift.SalesCount);

        var userName = await _db.Users.AsNoTracking()
            .Where(u => u.Id == shift.UserId)
            .Select(u => u.FullName)
            .FirstOrDefaultAsync(cancellationToken);

        var expectedCash = shift.OpeningCash + totals.Cash;
        return new ShiftDto(
            shift.Id,
            shift.Number,
            shift.UserId,
            userName,
            shift.OpenedAtUtc,
            shift.ClosedAtUtc,
            shift.IsOpen,
            shift.OpeningCash,
            totals.SalesCount,
            totals.Cash,
            totals.Transfer,
            totals.Other,
            totals.Cash + totals.Transfer + totals.Other,
            expectedCash,
            shift.CountedCash,
            shift.CountedCash is { } counted ? counted - expectedCash : null,
            shift.Notes);
    }

    private async Task<string> NextNumberAsync(CancellationToken cancellationToken)
    {
        var workspaceId = _currentUser.WorkspaceId ?? Guid.Empty;
        var last = await _db.Shifts.IgnoreQueryFilters()
            .Where(s => s.WorkspaceId == workspaceId && s.Number.StartsWith(NumberPrefix))
            .OrderByDescending(s => s.Number)
            .Select(s => s.Number)
            .FirstOrDefaultAsync(cancellationToken);
        var next = last is not null && int.TryParse(last[NumberPrefix.Length..], out var parsed) ? parsed + 1 : 1;
        return $"{NumberPrefix}{next:D6}";
    }

    private static ValidationAppException FieldError(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = [message] });
}
