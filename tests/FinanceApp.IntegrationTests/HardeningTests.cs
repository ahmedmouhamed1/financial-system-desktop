using System.Net;
using FluentAssertions;

namespace FinanceApp.IntegrationTests;

/// <summary>Section 11 hardening: idempotent POSTs and login rate limiting.</summary>
public sealed class HardeningTests
{
    private static DateOnly FutureDate(int days) => DateOnly.FromDateTime(DateTime.UtcNow.Date.AddDays(days));

    [Fact]
    public async Task Posting_the_same_sale_twice_with_one_key_creates_one_document()
    {
        await using var factory = new ApiFactory();
        using var http = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(http);
        var client = await ApiHelpers.CreateClientAsync(http, host.AccessToken);
        var item = await ApiHelpers.CreateStockItemAsync(http, host.AccessToken);
        await ApiHelpers.StockInAsync(http, host.AccessToken, item.Id, 10m);

        var body = new
        {
            clientId = client.Id,
            lines = new[] { new { stockItemId = item.Id, quantity = 2m, unitPrice = (decimal?)null } },
            discount = 0m,
            paidNow = 300m,
            paymentMethod = "Cash",
            plan = (object?)null,
        };

        var headers = new Dictionary<string, string> { ["Idempotency-Key"] = "sale-key-001" };

        var first = await ApiHelpers.PostAsync(http, "/api/v1/sales", body, host.AccessToken, headers: headers);
        var second = await ApiHelpers.PostAsync(http, "/api/v1/sales", body, host.AccessToken, headers: headers);

        first.StatusCode.Should().Be(HttpStatusCode.Created);
        second.StatusCode.Should().Be(HttpStatusCode.Created);

        var firstSale = await ApiHelpers.ReadAsync<SaleView>(first);
        var secondSale = await ApiHelpers.ReadAsync<SaleView>(second);
        secondSale.Id.Should().Be(firstSale.Id);
        secondSale.Number.Should().Be(firstSale.Number);

        var sales = await ApiHelpers.ReadAsync<SalePageView>(
            await ApiHelpers.GetAsync(http, "/api/v1/sales", host.AccessToken));
        sales.TotalCount.Should().Be(1);

        var items = await ApiHelpers.ReadAsync<StockPage>(
            await ApiHelpers.GetAsync(http, "/api/v1/stock-items", host.AccessToken));
        items.Items.Single().QuantityOnHand.Should().Be(8m); // only one decrement
    }

    [Fact]
    public async Task Posting_the_same_payment_twice_with_one_key_charges_once()
    {
        await using var factory = new ApiFactory();
        using var http = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(http);
        var client = await ApiHelpers.CreateClientAsync(http, host.AccessToken);
        var item = await ApiHelpers.CreateStockItemAsync(http, host.AccessToken, salePrice: 100m);
        await ApiHelpers.StockInAsync(http, host.AccessToken, item.Id, 10m);

        await ApiHelpers.SellAsync(
            http, host.AccessToken, client.Id, item.Id, 5m, null, 0m,
            new { type = "single", firstDueDate = FutureDate(10).ToString("yyyy-MM-dd") });

        var body = new { amount = 300m, date = (DateTime?)null, method = "Cash", note = "retry test" };
        var headers = new Dictionary<string, string> { ["Idempotency-Key"] = "payment-key-001" };

        var first = await ApiHelpers.PostAsync(http, $"/api/v1/clients/{client.Id}/payments", body, host.AccessToken, headers: headers);
        var second = await ApiHelpers.PostAsync(http, $"/api/v1/clients/{client.Id}/payments", body, host.AccessToken, headers: headers);

        first.StatusCode.Should().Be(HttpStatusCode.Created);
        second.StatusCode.Should().Be(HttpStatusCode.Created);

        var firstPayment = await ApiHelpers.ReadAsync<PaymentView>(first);
        var secondPayment = await ApiHelpers.ReadAsync<PaymentView>(second);
        secondPayment.Id.Should().Be(firstPayment.Id);

        var summary = await ApiHelpers.ReadAsync<ClientSummaryView>(
            await ApiHelpers.GetAsync(http, $"/api/v1/clients/{client.Id}", host.AccessToken));

        // 5 x 100 = 500 owed, 300 paid once (not twice).
        summary.Balance.Should().Be(200m);
    }

    [Fact]
    public async Task Login_is_rate_limited()
    {
        await using var factory = new ApiFactory();
        using var http = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(http);

        var sawTooManyRequests = false;
        for (var attempt = 0; attempt < 25; attempt++)
        {
            var response = await ApiHelpers.PostAsync(http, "/api/v1/auth/login", new
            {
                workspaceCode = host.WorkspaceCode,
                email = "owner@nile.test",
                password = "wrong",
            });

            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                sawTooManyRequests = true;
                var error = await ApiHelpers.ReadErrorAsync(response);
                error.Code.Should().Be("RATE_LIMITED");
                break;
            }
        }

        sawTooManyRequests.Should().BeTrue("the login endpoint is limited to 20 attempts per minute");
    }
}
