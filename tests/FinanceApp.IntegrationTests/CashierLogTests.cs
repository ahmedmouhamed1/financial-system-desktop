using System.Net;
using System.Text.Json;
using FluentAssertions;

namespace FinanceApp.IntegrationTests;

/// <summary>The managers' cashier log: what each cashier did and when.</summary>
public sealed class CashierLogTests
{
    [Fact]
    public async Task Managers_see_cashier_logins_customers_sales_and_till_events()
    {
        await using var factory = new ApiFactory();
        using var http = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(http);
        var cashier = await ApiHelpers.CreateMemberAndLoginAsync(http, host, "till1@example.com", role: "Cashier", fullName: "Till One");
        var item = await ApiHelpers.CreateStockItemAsync(http, host.AccessToken);
        await ApiHelpers.StockInAsync(http, host.AccessToken, item.Id, 5m);

        await ApiHelpers.PostAsync(http, "/api/v1/shifts/open", new { openingCash = 0m }, cashier.AccessToken);
        var customer = await ApiHelpers.CreateClientAsync(http, cashier.AccessToken, "Mona", "01099998888");
        (await ApiHelpers.PostAsync(http, "/api/v1/activity", new { action = "SaleHeld", details = "2 lines" }, cashier.AccessToken))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        await ApiHelpers.SellAsync(http, cashier.AccessToken, customer.Id, item.Id, 1m, null, 150m);

        var response = await ApiHelpers.GetAsync(http, "/api/v1/audit-logs?role=Cashier", host.AccessToken);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var items = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("items");
        var actions = items.EnumerateArray().Select(e => e.GetProperty("action").GetString()).ToList();
        actions.Should().Contain(["Login", "CustomerCreated", "SaleHeld", "Sale"]);
        items.EnumerateArray().Should().OnlyContain(e => e.GetProperty("userName").GetString() == "Till One");
    }

    [Fact]
    public async Task Unknown_till_actions_are_refused_and_cashiers_cannot_read_the_log()
    {
        await using var factory = new ApiFactory();
        using var http = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(http);
        var cashier = await ApiHelpers.CreateMemberAndLoginAsync(http, host, "till2@example.com", role: "Cashier");

        (await ApiHelpers.PostAsync(http, "/api/v1/activity", new { action = "PriceChange" }, cashier.AccessToken))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ApiHelpers.GetAsync(http, "/api/v1/audit-logs?role=Cashier", cashier.AccessToken))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
