using System.Net;
using System.Text.Json;
using FluentAssertions;

namespace FinanceApp.IntegrationTests;

/// <summary>Cashier shifts: income split into cash and bank transfer, counted cash at closing.</summary>
public sealed class ShiftTests
{
    private static decimal Money(JsonElement element, string name) =>
        decimal.Parse(element.GetProperty(name).GetString()!, System.Globalization.CultureInfo.InvariantCulture);

    [Fact]
    public async Task A_shift_splits_cash_and_bank_transfer_income_and_reports_the_cash_difference()
    {
        await using var factory = new ApiFactory();
        using var http = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(http);
        var cashier = await ApiHelpers.CreateMemberAndLoginAsync(http, host, "shift@example.com", role: "Cashier");
        var item = await ApiHelpers.CreateStockItemAsync(http, host.AccessToken, salePrice: 100m);
        await ApiHelpers.StockInAsync(http, host.AccessToken, item.Id, 10m);
        var customer = await ApiHelpers.CreateClientAsync(http, host.AccessToken);

        // Without an open shift the cashier cannot sell.
        var refused = await ApiHelpers.PostAsync(http, "/api/v1/sales", new
        {
            clientId = customer.Id, lines = new[] { new { stockItemId = item.Id, quantity = 1m } },
            discount = 0m, paidNow = 100m, paymentMethod = "Cash",
        }, cashier.AccessToken);
        refused.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await ApiHelpers.ReadErrorAsync(refused)).Code.Should().Be("SHIFT_NOT_OPEN");

        (await ApiHelpers.GetAsync(http, "/api/v1/shifts/current", cashier.AccessToken)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var opened = JsonDocument.Parse(await (await ApiHelpers.PostAsync(http, "/api/v1/shifts/open", new { openingCash = 200m }, cashier.AccessToken)).Content.ReadAsStringAsync()).RootElement;
        opened.GetProperty("number").GetString().Should().Be("SH-000001");

        async Task SellAsync(decimal quantity, string method)
        {
            var response = await ApiHelpers.PostAsync(http, "/api/v1/sales", new
            {
                clientId = customer.Id, lines = new[] { new { stockItemId = item.Id, quantity } },
                discount = 0m, paidNow = 100m * quantity, paymentMethod = method,
            }, cashier.AccessToken);
            response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        }

        await SellAsync(2m, "Cash");
        await SellAsync(1m, "Transfer");
        await SellAsync(1m, "Cash");

        var live = JsonDocument.Parse(await (await ApiHelpers.GetAsync(http, "/api/v1/shifts/current", cashier.AccessToken)).Content.ReadAsStringAsync()).RootElement;
        Money(live, "cashTotal").Should().Be(300m);
        Money(live, "transferTotal").Should().Be(100m);
        Money(live, "totalIncome").Should().Be(400m);
        Money(live, "expectedCash").Should().Be(500m);
        live.GetProperty("salesCount").GetInt32().Should().Be(3);

        var closed = JsonDocument.Parse(await (await ApiHelpers.PostAsync(http, "/api/v1/shifts/current/close", new { countedCash = 490m }, cashier.AccessToken)).Content.ReadAsStringAsync()).RootElement;
        closed.GetProperty("isOpen").GetBoolean().Should().BeFalse();
        Money(closed, "cashDifference").Should().Be(-10m);

        // Managers see the shift with the same split; cashiers cannot list shifts.
        var list = JsonDocument.Parse(await (await ApiHelpers.GetAsync(http, "/api/v1/shifts", host.AccessToken)).Content.ReadAsStringAsync()).RootElement;
        var first = list.GetProperty("items")[0];
        Money(first, "cashTotal").Should().Be(300m);
        Money(first, "transferTotal").Should().Be(100m);
        (await ApiHelpers.GetAsync(http, "/api/v1/shifts", cashier.AccessToken)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var log = await (await ApiHelpers.GetAsync(http, "/api/v1/audit-logs?role=Cashier", host.AccessToken)).Content.ReadAsStringAsync();
        log.Should().Contain("ShiftOpened").And.Contain("ShiftClosed").And.Contain("Transfer");
    }
}
