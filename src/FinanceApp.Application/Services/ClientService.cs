using FinanceApp.Application.Abstractions;
using FinanceApp.Application.Common;
using FinanceApp.Application.Dtos.Clients;
using FinanceApp.Domain.Common;
using FinanceApp.Domain.Entities;
using FinanceApp.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace FinanceApp.Application.Services;

/// <summary>FR-CLI-1/2 / API-23..25: client records and their account figures.</summary>
public sealed class ClientService
{
    private const int DefaultPageSize = 25;
    private const int MaxPageSize = 100;

    private readonly IAppDbContext _db;
    private readonly ICurrentUser _currentUser;
    private readonly IDateTimeProvider _clock;
    private readonly IMessageLocalizer _messages;
    private readonly IAuditService _audit;

    public ClientService(
        IAppDbContext db,
        ICurrentUser currentUser,
        IDateTimeProvider clock,
        IMessageLocalizer messages,
        IAuditService audit)
    {
        _db = db;
        _currentUser = currentUser;
        _clock = clock;
        _messages = messages;
        _audit = audit;
    }

    /// <summary>API-23: search by name or phone, filter by balance/overdue, sorted by balance descending.</summary>
    public async Task<ClientPage> ListAsync(
        string? search,
        bool? hasBalance,
        bool? overdue,
        int? page,
        int? pageSize,
        CancellationToken cancellationToken = default)
    {
        var pageNumber = Math.Max(1, page ?? 1);
        var size = Math.Clamp(pageSize ?? DefaultPageSize, 1, MaxPageSize);
        var today = _clock.TodayLocal;

        var query = _db.Clients.AsNoTracking().Where(c => !c.IsArchived && !c.IsWalkIn);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            var normalizedPhone = Client.NormalizePhone(search);
            var hasPhoneDigits = normalizedPhone.Length > 0;

            // Only search phones when the term actually contains digits: "" would match every row.
            query = query.Where(c =>
                c.Name.ToLower().Contains(term) ||
                (hasPhoneDigits && c.Phone.Contains(normalizedPhone)));
        }

        if (hasBalance == true)
        {
            query = query.Where(c => c.LedgerEntries.Sum(e => (decimal?)(e.Debit - e.Credit)) > 0m);
        }

        if (overdue == true)
        {
            query = query.Where(c => c.ScheduleItems.Any(s => s.Amount > s.PaidAmount && s.DueDate < today));
        }

        var total = await query.CountAsync(cancellationToken);

        var clients = await query
            .OrderByDescending(c => c.LedgerEntries.Sum(e => (decimal?)(e.Debit - e.Credit)))
            .ThenBy(c => c.Name)
            .Skip((pageNumber - 1) * size)
            .Take(size)
            .Select(c => new { c.Id, c.Name, c.Phone, c.Phone2, c.Address, c.Notes, c.IsArchived })
            .ToListAsync(cancellationToken);

        var ids = clients.Select(c => c.Id).ToList();
        var figures = await LoadFiguresAsync(ids, today, cancellationToken);

        var items = clients
            .Select(c =>
            {
                var figure = figures.GetValueOrDefault(c.Id);
                return new ClientDto(
                    c.Id,
                    c.Name,
                    c.Phone,
                    c.Phone2,
                    c.Address,
                    c.Notes,
                    c.IsArchived,
                    figure.Balance,
                    figure.TotalPurchases,
                    figure.Overdue,
                    figure.NextDue);
            })
            .ToList();

        return new ClientPage(items, pageNumber, size, total);
    }

    /// <summary>API-24 create (FR-CLI-1): name and phone are required, the phone is unique per workspace.</summary>
    public async Task<ClientDto> CreateAsync(CreateClientRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var name = Required(request.Name, "name");
        var phone = await EnsureUniquePhoneAsync(request.Phone, null, cancellationToken);

        var client = new Client
        {
            WorkspaceId = _currentUser.WorkspaceId ?? Guid.Empty,
            Name = name,
            Phone = phone,
            Phone2 = NormalizeOptionalPhone(request.Phone2),
            Address = string.IsNullOrWhiteSpace(request.Address) ? null : request.Address.Trim(),
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
        };

        _db.Clients.Add(client);
        _audit.Write(AuditActions.CustomerCreated, nameof(Client), client.Id, new { name = client.Name, phone = client.Phone });
        await _db.SaveChangesAsync(cancellationToken);

        return ToDto(client);
    }

    /// <summary>API-24 update.</summary>
    public async Task<ClientDto> UpdateAsync(
        Guid id,
        UpdateClientRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var client = await FindAsync(id, cancellationToken);

        if (request.Name is not null)
        {
            client.Name = Required(request.Name, "name");
        }

        if (request.Phone is not null)
        {
            client.Phone = await EnsureUniquePhoneAsync(request.Phone, id, cancellationToken);
        }

        if (request.Phone2 is not null)
        {
            client.Phone2 = NormalizeOptionalPhone(request.Phone2);
        }

        if (request.Address is not null)
        {
            client.Address = string.IsNullOrWhiteSpace(request.Address) ? null : request.Address.Trim();
        }

        if (request.Notes is not null)
        {
            client.Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        }

        await _db.SaveChangesAsync(cancellationToken);
        return await GetAsync(client.Id, cancellationToken);
    }

    /// <summary>API-25: one client with its account figures.</summary>
    /// <summary>Cashier lookup by mobile number (any format that normalizes to 01xxxxxxxxx).</summary>
    public async Task<ClientDto> FindByPhoneAsync(string rawPhone, CancellationToken cancellationToken = default)
    {
        var phone = Client.NormalizeMobile(rawPhone)
                    ?? throw FieldError("phone", _messages.Get("PHONE_INVALID", _currentUser.Language));
        var id = await _db.Clients.AsNoTracking()
            .Where(c => c.Phone == phone && !c.IsWalkIn)
            .Select(c => (Guid?)c.Id)
            .FirstOrDefaultAsync(cancellationToken);
        return id is { } found
            ? await GetAsync(found, cancellationToken)
            : throw new NotFoundAppException("No customer has this number.");
    }

    public async Task<ClientDto> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var client = await FindAsync(id, cancellationToken);
        var figures = await LoadFiguresAsync([client.Id], _clock.TodayLocal, cancellationToken);
        var figure = figures.GetValueOrDefault(client.Id);

        return new ClientDto(
            client.Id,
            client.Name,
            client.Phone,
            client.Phone2,
            client.Address,
            client.Notes,
            client.IsArchived,
            figure.Balance,
            figure.TotalPurchases,
            figure.Overdue,
            figure.NextDue);
    }

    internal async Task<Client> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await _db.Clients.FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
        ?? throw new NotFoundAppException("The client was not found.");

    /// <summary>BR-9: normalize before comparing, so "010 1234-5678" collides with "01012345678".</summary>
    private async Task<string> EnsureUniquePhoneAsync(string? rawPhone, Guid? excludeClientId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(rawPhone))
        {
            throw FieldError("phone", _messages.Get("FIELD_REQUIRED", _currentUser.Language));
        }

        // Customer numbers are Egyptian mobiles: 11 digits starting with 01.
        var phone = Client.NormalizeMobile(rawPhone)
                    ?? throw FieldError("phone", _messages.Get("PHONE_INVALID", _currentUser.Language));

        var exists = await _db.Clients.AnyAsync(
            c => c.Phone == phone && (excludeClientId == null || c.Id != excludeClientId),
            cancellationToken);

        if (exists)
        {
            throw new ConflictAppException(
                ErrorCodes.ClientPhoneDuplicate,
                _messages.Get(ErrorCodes.ClientPhoneDuplicate, _currentUser.Language),
                new { field = "phone" });
        }

        return phone;
    }

    private static string? NormalizeOptionalPhone(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var normalized = Client.NormalizePhone(raw);
        return normalized.Length == 0 ? null : normalized;
    }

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

    /// <summary>Account figures computed from the ledger and the schedule (BR-5, BR-8).</summary>
    private async Task<Dictionary<Guid, ClientFigure>> LoadFiguresAsync(
        IReadOnlyCollection<Guid> clientIds,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        if (clientIds.Count == 0)
        {
            return new Dictionary<Guid, ClientFigure>();
        }

        var ledger = await _db.LedgerEntries
            .AsNoTracking()
            .Where(e => clientIds.Contains(e.ClientId))
            .GroupBy(e => e.ClientId)
            .Select(g => new
            {
                ClientId = g.Key,
                Debit = g.Sum(e => e.Debit),
                Credit = g.Sum(e => e.Credit),
                Purchases = g.Where(e => e.Type == LedgerType.Sale).Sum(e => e.Debit),
            })
            .ToDictionaryAsync(x => x.ClientId, cancellationToken);

        var schedule = await _db.ScheduleItems
            .AsNoTracking()
            .Where(s => clientIds.Contains(s.ClientId) && s.PaidAmount < s.Amount)
            .Select(s => new { s.ClientId, s.DueDate, Outstanding = s.Amount - s.PaidAmount })
            .ToListAsync(cancellationToken);

        var figures = new Dictionary<Guid, ClientFigure>();

        foreach (var clientId in clientIds)
        {
            var entry = ledger.GetValueOrDefault(clientId);
            var outstanding = schedule.Where(s => s.ClientId == clientId).ToList();

            figures[clientId] = new ClientFigure(
                (entry?.Debit ?? 0m) - (entry?.Credit ?? 0m),
                entry?.Purchases ?? 0m,
                outstanding.Where(s => s.DueDate < today).Sum(s => s.Outstanding),
                outstanding.Count == 0 ? null : outstanding.Min(s => s.DueDate));
        }

        return figures;
    }

    private readonly record struct ClientFigure(decimal Balance, decimal TotalPurchases, decimal Overdue, DateOnly? NextDue);

    public static ClientDto ToDto(Client client) =>
        new(client.Id, client.Name, client.Phone, client.Phone2, client.Address, client.Notes, client.IsArchived, 0m, 0m, 0m, null);
}
