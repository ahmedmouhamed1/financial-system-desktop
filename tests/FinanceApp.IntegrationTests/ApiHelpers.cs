using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace FinanceApp.IntegrationTests;

/// <summary>Small helpers so the tests read like the API documentation.</summary>
internal static class ApiHelpers
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        // The API sends money/quantities as decimal strings (Section 6).
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    public static Task<HttpResponseMessage> PostAsync(
        HttpClient client,
        string path,
        object body,
        string? token = null,
        string? language = null,
        IDictionary<string, string>? headers = null) =>
        SendAsync(client, HttpMethod.Post, path, body, token, language, headers);

    public static Task<HttpResponseMessage> PutAsync(HttpClient client, string path, object body, string? token = null) =>
        SendAsync(client, HttpMethod.Put, path, body, token, null);

    public static Task<HttpResponseMessage> PatchAsync(HttpClient client, string path, object body, string? token = null) =>
        SendAsync(client, HttpMethod.Patch, path, body, token, null);

    public static Task<HttpResponseMessage> GetAsync(HttpClient client, string path, string? token = null) =>
        SendAsync(client, HttpMethod.Get, path, null, token, null);

    public static async Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        HttpMethod method,
        string path,
        object? body,
        string? token,
        string? language,
        IDictionary<string, string>? headers = null)
    {
        var request = new HttpRequestMessage(method, path);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, options: Json);
        }

        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        if (language is not null)
        {
            request.Headers.AcceptLanguage.Add(new StringWithQualityHeaderValue(language));
        }

        if (headers is not null)
        {
            foreach (var (key, value) in headers)
            {
                request.Headers.TryAddWithoutValidation(key, value);
            }
        }

        return await client.SendAsync(request);
    }

    public static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        var payload = await response.Content.ReadAsStringAsync();
        return JsonSerializer.Deserialize<T>(payload, Json)
               ?? throw new InvalidOperationException($"Could not read {typeof(T).Name} from: {payload}");
    }

    public static async Task<ErrorEnvelope> ReadErrorAsync(HttpResponseMessage response)
    {
        var payload = await response.Content.ReadAsStringAsync();
        return JsonSerializer.Deserialize<ErrorEnvelope>(payload, Json)
               ?? throw new InvalidOperationException($"Could not read the error envelope from: {payload}");
    }

    /// <summary>API-1 with sensible defaults; returns the created workspace session.</summary>
    public static async Task<AuthSession> CreateWorkspaceAsync(
        HttpClient client,
        string workspaceName = "Nile Trading",
        string email = "owner@nile.test",
        string password = "Passw0rd!",
        string? workspaceCode = null)
    {
        var response = await PostAsync(client, "/api/v1/auth/workspaces", new
        {
            workspaceName,
            fullName = "Host User",
            email,
            password,
            workspaceCode,
        });

        var body = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Creating the workspace failed ({response.StatusCode}): {body}");
        }

        var result = JsonSerializer.Deserialize<AuthResult>(body, Json)!;
        return new AuthSession(result.AccessToken, result.RefreshToken, result.WorkspaceCode, result.User);
    }

    public static async Task<AuthSession> LoginAsync(HttpClient client, string workspaceCode, string email, string password)
    {
        var response = await PostAsync(client, "/api/v1/auth/login", new { workspaceCode, email, password });
        var body = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Login failed ({response.StatusCode}): {body}");
        }

        var result = JsonSerializer.Deserialize<AuthResult>(body, Json)!;
        return new AuthSession(result.AccessToken, result.RefreshToken, result.WorkspaceCode, result.User);
    }

    public static async Task<AuthSession> RequestAccessAsync(
        HttpClient client,
        string workspaceCode,
        string email = "staff@nile.test",
        string password = "Passw0rd!")
    {
        var response = await PostAsync(client, "/api/v1/auth/request-access", new
        {
            workspaceCode,
            fullName = "New Staff",
            email,
            password,
        });

        var body = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Request access failed ({response.StatusCode}): {body}");
        }

        var created = JsonSerializer.Deserialize<RequestAccessResult>(body, Json)!;
        return new AuthSession(string.Empty, string.Empty, workspaceCode, new UserSummary(created.UserId, "New Staff", email, "Staff", "Pending"));
    }

    /// <summary>API-9 as the host, returning a logged-in session for the new member.</summary>
    public static async Task<AuthSession> CreateMemberAndLoginAsync(
        HttpClient client,
        AuthSession host,
        string email,
        string role = "Staff",
        string fullName = "Team Member")
    {
        var created = await PostAsync(client, "/api/v1/users", new
        {
            fullName,
            email,
            password = "Passw0rd!",
            role,
        }, host.AccessToken);

        var body = await created.Content.ReadAsStringAsync();
        if (!created.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Creating the member failed ({created.StatusCode}): {body}");
        }

        return await LoginAsync(client, host.WorkspaceCode, email, "Passw0rd!");
    }

    /// <summary>API-13 helper.</summary>
    public static async Task<StockItemView> CreateStockItemAsync(
        HttpClient client,
        string token,
        string code = "A-1024",
        string nameEn = "Engine oil",
        string? nameAr = "زيت محرك",
        decimal purchasePrice = 100m,
        decimal salePrice = 150m,
        decimal lowStockThreshold = 5m,
        string unit = "piece")
    {
        var response = await PostAsync(client, "/api/v1/stock-items", new
        {
            code,
            nameEn,
            nameAr,
            unit,
            purchasePrice,
            salePrice,
            lowStockThreshold,
            category = "Oils",
            notes = (string?)null,
        }, token);

        var body = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Creating the stock item failed ({response.StatusCode}): {body}");
        }

        return JsonSerializer.Deserialize<StockItemView>(body, Json)!;
    }

    /// <summary>API-24 helper.</summary>
    public static async Task<ClientView> CreateClientAsync(
        HttpClient client,
        string token,
        string name = "Ahmed Mahmoud",
        string phone = "01012345678")
    {
        var response = await PostAsync(client, "/api/v1/clients", new
        {
            name,
            phone,
            phone2 = (string?)null,
            address = "Cairo",
            notes = (string?)null,
        }, token);

        var body = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Creating the client failed ({response.StatusCode}): {body}");
        }

        return JsonSerializer.Deserialize<ClientView>(body, Json)!;
    }

    /// <summary>API-17 helper so a sale has stock to take from.</summary>
    public static async Task StockInAsync(HttpClient client, string token, Guid itemId, decimal quantity, decimal? unitCost = null)
    {
        var response = await PostAsync(client, "/api/v1/stock-in", new
        {
            updatePurchasePrice = false,
            lines = new[] { new { stockItemId = itemId, quantity, unitCost } },
        }, token);

        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"Stock-in failed ({response.StatusCode}): {await response.Content.ReadAsStringAsync()}");
        }
    }

    /// <summary>API-20 helper that returns the posted sale or throws with the error body.</summary>
    public static async Task<SaleView> SellAsync(
        HttpClient client,
        string token,
        Guid clientId,
        Guid itemId,
        decimal quantity,
        decimal? unitPrice,
        decimal paidNow,
        object? plan = null,
        decimal discount = 0m)
    {
        var response = await PostAsync(client, "/api/v1/sales", new
        {
            clientId,
            lines = new[] { new { stockItemId = itemId, quantity, unitPrice } },
            discount,
            paidNow,
            paymentMethod = "Cash",
            notes = (string?)null,
            plan,
        }, token);

        var body = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Sale failed ({response.StatusCode}): {body}");
        }

        return JsonSerializer.Deserialize<SaleView>(body, Json)!;
    }
}

internal sealed record SaleLineView(
    Guid Id,
    Guid StockItemId,
    string ItemCode,
    string ItemName,
    decimal Quantity,
    decimal UnitPrice,
    decimal LineTotal);

internal sealed record ScheduleItemView(
    Guid Id,
    int InstallmentNo,
    DateOnly DueDate,
    decimal Amount,
    decimal PaidAmount,
    decimal Outstanding,
    string Status);

internal sealed record SaleView(
    Guid Id,
    string Number,
    DateTime DateUtc,
    Guid ClientId,
    decimal Subtotal,
    decimal Discount,
    decimal Total,
    decimal PaidNow,
    decimal Remaining,
    string PaymentMethod,
    string? Notes,
    string Status,
    IReadOnlyList<SaleLineView> Lines,
    IReadOnlyList<ScheduleItemView> Schedule);

internal sealed record SalePageView(IReadOnlyList<SaleView> Items, int Page, int PageSize, int TotalCount);

internal sealed record ClientSummaryView(
    Guid Id,
    string Name,
    string Phone,
    decimal Balance,
    decimal TotalPurchases,
    decimal TotalPaid,
    decimal NextDueAmount,
    DateOnly? NextDueDate,
    decimal OverdueAmount);

internal sealed record LedgerEntryView(
    Guid Id,
    DateTime DateUtc,
    string Type,
    string? ReferenceNumber,
    string? Description,
    decimal Debit,
    decimal Credit,
    decimal BalanceAfter,
    IReadOnlyList<string> Items);

internal sealed record LedgerPageView(IReadOnlyList<LedgerEntryView> Items, int Page, int PageSize, int TotalCount);

internal sealed record ClientScheduleItemView(
    Guid Id,
    Guid SaleDocumentId,
    int InstallmentNo,
    DateOnly DueDate,
    decimal Amount,
    decimal PaidAmount,
    decimal Outstanding,
    string Status);

internal sealed record PaymentView(
    Guid Id,
    Guid ClientId,
    DateTime DateUtc,
    decimal Amount,
    string Method,
    string? Note,
    string Status,
    IReadOnlyList<PaymentAllocationView> Allocations);

internal sealed record PaymentAllocationView(Guid ScheduleItemId, decimal Amount);

internal sealed record DuePaymentView(
    Guid ClientId,
    string ClientName,
    string Phone,
    DateOnly DueDate,
    decimal Outstanding,
    string Status);

internal sealed record SalesPointView(DateOnly Date, decimal Total);

internal sealed record DashboardView(
    decimal StockValueAtCost,
    int ItemsBelowThreshold,
    decimal TodaySales,
    decimal TotalReceivables,
    decimal OverdueReceivables,
    IReadOnlyList<DuePaymentView> DueInNextSevenDays,
    IReadOnlyList<SalesPointView> SalesLast30Days);

internal sealed record SettingsView(
    string Language,
    string Theme,
    string CurrencyCode,
    string CurrencySymbol,
    string DateFormat,
    decimal DefaultLowStockThreshold,
    bool AllowStaffPriceOverride,
    bool UseArabicIndicDigits);

internal sealed record AuditLogView(
    Guid Id,
    DateTime CreatedAtUtc,
    Guid? UserId,
    string? UserName,
    string Action,
    string EntityType,
    Guid? EntityId,
    string? DetailsJson);

internal sealed record AuditPageView(IReadOnlyList<AuditLogView> Items, int Page, int PageSize, int TotalCount);

internal sealed record StockItemView(
    Guid Id,
    string Code,
    string NameEn,
    string? NameAr,
    string Unit,
    decimal PurchasePrice,
    decimal SalePrice,
    decimal QuantityOnHand,
    decimal LowStockThreshold,
    bool IsArchived,
    bool IsLowStock,
    int Version = 0);

internal sealed record StockPage(IReadOnlyList<StockItemView> Items, int Page, int PageSize, int TotalCount);

internal sealed record StockMovementView(
    Guid Id,
    string DocumentType,
    Guid DocumentId,
    string ItemCode,
    string ItemName,
    string Direction,
    decimal Quantity,
    decimal UnitPrice,
    decimal LineTotal);

internal sealed record PriceHistoryView(decimal OldPurchasePrice, decimal NewPurchasePrice, decimal OldSalePrice, decimal NewSalePrice);

internal sealed record StockItemDetailView(
    StockItemView Item,
    IReadOnlyList<PriceHistoryView> PriceHistory,
    IReadOnlyList<StockMovementView> Movements);

internal sealed record StockInLineView(
    Guid Id,
    Guid StockItemId,
    string ItemCode,
    string ItemName,
    decimal Quantity,
    decimal UnitCost,
    decimal LineTotal);

internal sealed record StockInView(
    Guid Id,
    string Number,
    DateTime DateUtc,
    string? SupplierName,
    string? Notes,
    decimal TotalCost,
    string Status,
    IReadOnlyList<StockInLineView> Lines);

internal sealed record StockInPage(IReadOnlyList<StockInView> Items, int Page, int PageSize, int TotalCount);

internal sealed record ClientView(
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

internal sealed record ClientPageView(IReadOnlyList<ClientView> Items, int Page, int PageSize, int TotalCount);

internal sealed record AuthSession(string AccessToken, string RefreshToken, string WorkspaceCode, UserSummary User);

internal sealed record UserSummary(Guid Id, string FullName, string Email, string Role, string Status);

internal sealed record RequestAccessResult(Guid UserId, string Status, string WorkspaceName);

internal sealed record AuthResult(string AccessToken, string RefreshToken, DateTime AccessTokenExpiresAtUtc, string WorkspaceCode, UserSummary User);

internal sealed record ErrorEnvelope(string Code, string Message);
