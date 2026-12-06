using System.Net;
using System.Text.Json;
using FluentAssertions;

namespace FinanceApp.IntegrationTests;

/// <summary>The Cashier role: sells to a named customer, never sees cost prices or back-office data.</summary>
public sealed class CashierRoleTests
{
    private static async Task<(AuthSession host, AuthSession cashier, StockItemView item)> SeedAsync(HttpClient http)
    {
        var host = await ApiHelpers.CreateWorkspaceAsync(http);
        var cashier = await ApiHelpers.CreateMemberAndLoginAsync(http, host, "cashier@example.com", role: "Cashier");
        var item = await ApiHelpers.CreateStockItemAsync(http, host.AccessToken, purchasePrice: 100m, salePrice: 150m);
        await ApiHelpers.StockInAsync(http, host.AccessToken, item.Id, 10m);
        await ApiHelpers.PostAsync(http, "/api/v1/shifts/open", new { openingCash = 0m }, cashier.AccessToken);
        return (host, cashier, item);
    }

    [Fact]
    public async Task A_cashier_never_receives_cost_prices()
    {
        await using var factory = new ApiFactory();
        using var http = factory.CreateClient();
        var (host, cashier, item) = await SeedAsync(http);

        var list = await (await ApiHelpers.GetAsync(http, "/api/v1/stock-items", cashier.AccessToken)).Content.ReadAsStringAsync();
        var first = JsonDocument.Parse(list).RootElement.GetProperty("items")[0];
        first.TryGetProperty("purchasePrice", out _).Should().BeFalse();
        first.GetProperty("salePrice").GetString().Should().Be("150.00");

        var detail = JsonDocument.Parse(await (await ApiHelpers.GetAsync(http, $"/api/v1/stock-items/{item.Id}", cashier.AccessToken)).Content.ReadAsStringAsync()).RootElement;
        detail.GetProperty("item").TryGetProperty("purchasePrice", out _).Should().BeFalse();
        detail.GetProperty("movements").GetArrayLength().Should().Be(0);

        var scanned = JsonDocument.Parse(await (await ApiHelpers.GetAsync(http, "/api/v1/stock-items/by-barcode/A-1024", cashier.AccessToken)).Content.ReadAsStringAsync()).RootElement;
        scanned.TryGetProperty("purchasePrice", out _).Should().BeFalse();

        // An admin still sees it.
        var adminList = await (await ApiHelpers.GetAsync(http, "/api/v1/stock-items", host.AccessToken)).Content.ReadAsStringAsync();
        JsonDocument.Parse(adminList).RootElement.GetProperty("items")[0].GetProperty("purchasePrice").GetString().Should().Be("100.00");
    }

    [Theory]
    [InlineData("GET", "/api/v1/dashboard")]
    [InlineData("GET", "/api/v1/stock-in")]
    [InlineData("GET", "/api/v1/audit-logs")]
    [InlineData("GET", "/api/v1/users")]
    [InlineData("GET", "/api/v1/stock-items/next-barcode")]
    public async Task A_cashier_cannot_open_back_office_endpoints(string method, string path)
    {
        await using var factory = new ApiFactory();
        using var http = factory.CreateClient();
        var (_, cashier, _) = await SeedAsync(http);

        var response = await ApiHelpers.SendAsync(http, new HttpMethod(method), path, null, cashier.AccessToken, null);
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task A_cashier_cannot_create_or_edit_items()
    {
        await using var factory = new ApiFactory();
        using var http = factory.CreateClient();
        var (_, cashier, item) = await SeedAsync(http);

        var create = await ApiHelpers.PostAsync(http, "/api/v1/stock-items", new
        {
            code = "X-1", nameEn = "X", unit = "piece", purchasePrice = 1m, salePrice = 2m, lowStockThreshold = 0m,
        }, cashier.AccessToken);
        create.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var edit = await ApiHelpers.PutAsync(http, $"/api/v1/stock-items/{item.Id}", new { nameEn = "Renamed" }, cashier.AccessToken);
        edit.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task A_cashier_must_name_the_customer_and_can_add_one_by_mobile_number()
    {
        await using var factory = new ApiFactory();
        using var http = factory.CreateClient();
        var (_, cashier, item) = await SeedAsync(http);

        var anonymous = await ApiHelpers.PostAsync(http, "/api/v1/sales", new
        {
            lines = new[] { new { stockItemId = item.Id, quantity = 1m } },
            discount = 0m, paidNow = 150m, paymentMethod = "Cash",
        }, cashier.AccessToken);
        anonymous.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await ApiHelpers.ReadErrorAsync(anonymous)).Code.Should().Be("CUSTOMER_REQUIRED");

        var missing = await ApiHelpers.GetAsync(http, "/api/v1/clients/by-phone/01122334455", cashier.AccessToken);
        missing.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var customer = await ApiHelpers.CreateClientAsync(http, cashier.AccessToken, "Walk-in Mona", "+20 112 233 4455");
        customer.Phone.Should().Be("01122334455");

        var found = await ApiHelpers.ReadAsync<ClientView>(
            await ApiHelpers.GetAsync(http, "/api/v1/clients/by-phone/01122334455", cashier.AccessToken));
        found.Id.Should().Be(customer.Id);

        var sale = await ApiHelpers.PostAsync(http, "/api/v1/sales", new
        {
            clientId = customer.Id,
            lines = new[] { new { stockItemId = item.Id, quantity = 1m } },
            discount = 0m, paidNow = 150m, paymentMethod = "Cash", amountTendered = 200m,
        }, cashier.AccessToken);
        sale.StatusCode.Should().Be(HttpStatusCode.Created, await sale.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("0101234567")]   // 10 digits
    [InlineData("021234567890")] // landline-style, does not start with 01
    [InlineData("12345678901")]  // 11 digits not starting with 01
    public async Task Customer_numbers_must_be_11_digits_starting_with_01(string phone)
    {
        await using var factory = new ApiFactory();
        using var http = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(http);

        var response = await ApiHelpers.PostAsync(http, "/api/v1/clients", new { name = "Bad", phone }, host.AccessToken);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
