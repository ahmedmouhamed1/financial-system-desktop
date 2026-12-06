using System.Net;
using FluentAssertions;

namespace FinanceApp.IntegrationTests;

/// <summary>Barcode lookup/generation and the cashier's walk-in (cash customer) sales.</summary>
public sealed class CashierAndBarcodeTests
{
    private static async Task<BarcodeItemView> CreateWithBarcodeAsync(
        HttpClient http,
        string token,
        string code,
        string? barcode)
    {
        var response = await ApiHelpers.PostAsync(http, "/api/v1/stock-items", new
        {
            code,
            nameEn = "Item " + code,
            nameAr = (string?)null,
            unit = "piece",
            purchasePrice = 5m,
            salePrice = 10m,
            lowStockThreshold = 0m,
            category = (string?)null,
            notes = (string?)null,
            barcode,
        }, token);

        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return await ApiHelpers.ReadAsync<BarcodeItemView>(response);
    }

    [Fact]
    public async Task A_manufacturer_barcode_is_found_by_the_scanner_lookup()
    {
        await using var factory = new ApiFactory();
        using var http = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(http);

        var item = await CreateWithBarcodeAsync(http, host.AccessToken, "MILK-1", "5901234123457");
        item.Barcode.Should().Be("5901234123457");

        var found = await ApiHelpers.ReadAsync<BarcodeItemView>(
            await ApiHelpers.GetAsync(http, "/api/v1/stock-items/by-barcode/5901234123457", host.AccessToken));
        found.Id.Should().Be(item.Id);

        // Labels for items without a barcode encode the item code; the same lookup finds it.
        var byCode = await ApiHelpers.ReadAsync<BarcodeItemView>(
            await ApiHelpers.GetAsync(http, "/api/v1/stock-items/by-barcode/milk-1", host.AccessToken));
        byCode.Id.Should().Be(item.Id);

        var missing = await ApiHelpers.GetAsync(http, "/api/v1/stock-items/by-barcode/0000000000000", host.AccessToken);
        missing.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ApiHelpers.ReadErrorAsync(missing)).Code.Should().Be("BARCODE_NOT_FOUND");
    }

    [Fact]
    public async Task Barcodes_are_unique_and_check_digits_are_validated()
    {
        await using var factory = new ApiFactory();
        using var http = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(http);

        await CreateWithBarcodeAsync(http, host.AccessToken, "A-1", "5901234123457");

        var duplicate = await ApiHelpers.PostAsync(http, "/api/v1/stock-items", new
        {
            code = "A-2", nameEn = "Other", unit = "piece", purchasePrice = 1m, salePrice = 2m,
            lowStockThreshold = 0m, barcode = "5901234123457",
        }, host.AccessToken);
        duplicate.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ApiHelpers.ReadErrorAsync(duplicate)).Code.Should().Be("STOCK_BARCODE_DUPLICATE");

        var badCheckDigit = await ApiHelpers.PostAsync(http, "/api/v1/stock-items", new
        {
            code = "A-3", nameEn = "Typo", unit = "piece", purchasePrice = 1m, salePrice = 2m,
            lowStockThreshold = 0m, barcode = "5901234123458",
        }, host.AccessToken);
        badCheckDigit.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Generated_barcodes_are_sequential_in_store_ean13_codes()
    {
        await using var factory = new ApiFactory();
        using var http = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(http);

        var first = await CreateWithBarcodeAsync(http, host.AccessToken, "G-1", null);
        var second = await CreateWithBarcodeAsync(http, host.AccessToken, "G-2", null);

        var one = await ApiHelpers.ReadAsync<BarcodeItemView>(
            await ApiHelpers.PostAsync(http, $"/api/v1/stock-items/{first.Id}/generate-barcode", new { }, host.AccessToken));
        var two = await ApiHelpers.ReadAsync<BarcodeItemView>(
            await ApiHelpers.PostAsync(http, $"/api/v1/stock-items/{second.Id}/generate-barcode", new { }, host.AccessToken));

        one.Barcode.Should().Be("2000000000015");
        two.Barcode.Should().Be("2000000000022");

        var next = await ApiHelpers.ReadAsync<NextBarcodeView>(
            await ApiHelpers.GetAsync(http, "/api/v1/stock-items/next-barcode", host.AccessToken));
        next.Barcode.Should().Be("2000000000039");
    }

    [Fact]
    public async Task A_cash_sale_without_a_client_uses_the_walk_in_customer_and_returns_the_change()
    {
        await using var factory = new ApiFactory();
        using var http = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(http);
        var item = await CreateWithBarcodeAsync(http, host.AccessToken, "W-1", null);
        await ApiHelpers.StockInAsync(http, host.AccessToken, item.Id, 10m);

        var response = await ApiHelpers.PostAsync(http, "/api/v1/sales", new
        {
            clientId = (Guid?)null,
            lines = new[] { new { stockItemId = item.Id, quantity = 3m, unitPrice = (decimal?)null } },
            discount = 0m,
            paidNow = 30m,
            paymentMethod = "Cash",
            amountTendered = 50m,
        }, host.AccessToken);

        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var sale = await ApiHelpers.ReadAsync<CashierSaleView>(response);
        sale.IsWalkIn.Should().BeTrue();
        sale.Total.Should().Be(30m);
        sale.ChangeDue.Should().Be(20m);

        // The walk-in customer is reused and never appears in the client list.
        var again = await ApiHelpers.ReadAsync<CashierSaleView>(await ApiHelpers.PostAsync(http, "/api/v1/sales", new
        {
            lines = new[] { new { stockItemId = item.Id, quantity = 1m } },
            discount = 0m,
            paidNow = 10m,
            paymentMethod = "Cash",
        }, host.AccessToken));
        again.ClientId.Should().Be(sale.ClientId);

        var clients = await ApiHelpers.ReadAsync<ClientPageView>(
            await ApiHelpers.GetAsync(http, "/api/v1/clients", host.AccessToken));
        clients.Items.Should().NotContain(c => c.Id == sale.ClientId);
    }

    [Fact]
    public async Task A_walk_in_customer_cannot_buy_on_credit()
    {
        await using var factory = new ApiFactory();
        using var http = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(http);
        var item = await CreateWithBarcodeAsync(http, host.AccessToken, "W-2", null);
        await ApiHelpers.StockInAsync(http, host.AccessToken, item.Id, 5m);

        var response = await ApiHelpers.PostAsync(http, "/api/v1/sales", new
        {
            lines = new[] { new { stockItemId = item.Id, quantity = 1m } },
            discount = 0m,
            paidNow = 4m,
            paymentMethod = "Cash",
        }, host.AccessToken);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await ApiHelpers.ReadErrorAsync(response)).Code.Should().Be("WALK_IN_MUST_PAY_IN_FULL");
    }
}

internal sealed record BarcodeItemView(Guid Id, string Code, string? Barcode, string NameEn);

internal sealed record NextBarcodeView(string Barcode);

internal sealed record CashierSaleView(
    Guid Id,
    string Number,
    Guid ClientId,
    string? ClientName,
    bool IsWalkIn,
    decimal Total,
    decimal PaidNow,
    decimal Remaining,
    decimal? AmountTendered,
    decimal? ChangeDue);
