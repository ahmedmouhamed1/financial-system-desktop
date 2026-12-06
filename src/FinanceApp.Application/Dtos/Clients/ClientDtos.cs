namespace FinanceApp.Application.Dtos.Clients;

/// <summary>FR-CLI-1/2 with the account figures the list needs (balance, next due, overdue).</summary>
public sealed record ClientDto(
    Guid Id,
    string Name,
    string Phone,
    string? Phone2,
    string? Address,
    string? Notes,
    bool IsArchived,
    decimal Balance,
    decimal TotalPurchases,
    decimal OverdueAmount,
    DateOnly? NextDueDate);

public sealed record CreateClientRequest(string Name, string Phone, string? Phone2, string? Address, string? Notes);

public sealed record UpdateClientRequest(string? Name, string? Phone, string? Phone2, string? Address, string? Notes);

public sealed record ClientPage(IReadOnlyList<ClientDto> Items, int Page, int PageSize, int TotalCount);
