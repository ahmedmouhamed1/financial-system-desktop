using System.Net;
using FluentAssertions;

namespace FinanceApp.IntegrationTests;

/// <summary>Items sold by length and manual barcodes for items that come without one.</summary>
public sealed class MeterAndManualBarcodeTests
{
    [Fact]
    public async Task Cable_sold_by_the_meter_uses_decimal_lengths_and_a_price_per_meter()
    {
        await using var factory = new ApiFactory();
        using var http = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(http);
        var client = await ApiHelpers.CreateClientAsync(http, host.AccessToken);

        var cable = await ApiHelpers.CreateStockItemAsync(http, host.AccessToken, "CBL-2.5", "Cable 2.5 mm", unit: "m", purchasePrice: 8m, salePrice: 12.50m);
        await ApiHelpers.StockInAsync(http, host.AccessToken, cable.Id, 100m);

        var sale = await ApiHelpers.SellAsync(http, host.AccessToken, client.Id, cable.Id, 2.75m, null, 34.38m);
        sale.Total.Should().Be(34.38m); // 2.75 m x 12.50 = 34.375, rounded to 34.38

        var items = await ApiHelpers.ReadAsync<StockPage>(await ApiHelpers.GetAsync(http, "/api/v1/stock-items", host.AccessToken));
        items.Items.Single().QuantityOnHand.Should().Be(97.25m);
        items.Items.Single().Unit.Should().Be("m");
    }

    [Fact]
    public async Task A_manual_barcode_can_be_typed_for_an_item_without_one_and_is_found_by_the_scanner()
    {
        await using var factory = new ApiFactory();
        using var http = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(http);
        var item = await ApiHelpers.CreateStockItemAsync(http, host.AccessToken, "NAILS", "Nails 5 cm");

        var update = await ApiHelpers.PutAsync(http, $"/api/v1/stock-items/{item.Id}", new { barcode = "NAIL-05CM" }, host.AccessToken);
        update.StatusCode.Should().Be(HttpStatusCode.OK, await update.Content.ReadAsStringAsync());

        var found = await ApiHelpers.ReadAsync<BarcodeItemView>(
            await ApiHelpers.GetAsync(http, "/api/v1/stock-items/by-barcode/NAIL-05CM", host.AccessToken));
        found.Id.Should().Be(item.Id);

        // Arabic or other non-ASCII text cannot be printed as a Code 128 barcode.
        var arabic = await ApiHelpers.PutAsync(http, $"/api/v1/stock-items/{item.Id}", new { barcode = "مسامير" }, host.AccessToken);
        arabic.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
