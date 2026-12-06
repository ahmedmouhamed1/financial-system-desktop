using System.Net;
using FluentAssertions;

namespace FinanceApp.IntegrationTests;

/// <summary>
/// Phase 3: FR-STK-1..6 and FR-IN-1..5 through the real API (API-12..19).
/// Covers the phase acceptance: stock-in raises the quantity and the movement keeps name and code.
/// </summary>
public sealed class StockFlowTests
{
    private static async Task<StockItemView> SeedItemAsync(HttpClient client, AuthSession host, string code = "A-1024") =>
        await ApiHelpers.CreateStockItemAsync(client, host.AccessToken, code);

    [Fact]
    public async Task Items_can_be_listed_searched_and_paged()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(client);

        await ApiHelpers.CreateStockItemAsync(client, host.AccessToken, "A-100", "Engine oil");
        await ApiHelpers.CreateStockItemAsync(client, host.AccessToken, "B-200", "Brake pads");
        await ApiHelpers.CreateStockItemAsync(client, host.AccessToken, "C-300", "Air filter");

        var all = await ApiHelpers.GetAsync(client, "/api/v1/stock-items", host.AccessToken);
        var page = await ApiHelpers.ReadAsync<StockPage>(all);

        page.TotalCount.Should().Be(3);
        page.Page.Should().Be(1);
        page.PageSize.Should().Be(25);

        var searched = await ApiHelpers.ReadAsync<StockPage>(
            await ApiHelpers.GetAsync(client, "/api/v1/stock-items?search=brake", host.AccessToken));
        searched.Items.Should().ContainSingle().Which.Code.Should().Be("B-200");

        var paged = await ApiHelpers.ReadAsync<StockPage>(
            await ApiHelpers.GetAsync(client, "/api/v1/stock-items?page=2&pageSize=2", host.AccessToken));
        paged.Items.Should().HaveCount(1);
        paged.TotalCount.Should().Be(3);
    }

    [Fact]
    public async Task Only_the_manager_can_add_or_edit_items_and_receive_stock()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(client);
        var staff = await ApiHelpers.CreateMemberAndLoginAsync(client, host, "staff@nile.test");

        var staffCreate = await ApiHelpers.PostAsync(client, "/api/v1/stock-items", new
        {
            code = "S-1", nameEn = "Staff item", unit = "piece", purchasePrice = 1m, salePrice = 2m, lowStockThreshold = 0m,
        }, staff.AccessToken);
        staffCreate.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var item = await ApiHelpers.CreateStockItemAsync(client, host.AccessToken, "S-1", "Manager item");

        var staffStockIn = await ApiHelpers.PostAsync(client, "/api/v1/stock-in", new
        {
            lines = new[] { new { stockItemId = item.Id, quantity = 3m, unitCost = 1m } },
        }, staff.AccessToken);
        staffStockIn.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var priceChange = await ApiHelpers.PutAsync(client, $"/api/v1/stock-items/{item.Id}", new
        {
            salePrice = 999m,
        }, staff.AccessToken);

        priceChange.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var nameChange = await ApiHelpers.PutAsync(client, $"/api/v1/stock-items/{item.Id}", new
        {
            nameEn = "Staff item renamed",
        }, staff.AccessToken);

        nameChange.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Price_changes_by_an_admin_are_recorded_in_the_history()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(client);
        var item = await SeedItemAsync(client, host);

        var update = await ApiHelpers.PutAsync(client, $"/api/v1/stock-items/{item.Id}", new
        {
            purchasePrice = 120m,
            salePrice = 180m,
        }, host.AccessToken);
        update.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ApiHelpers.ReadAsync<StockItemView>(update)).SalePrice.Should().Be(180m);

        var detail = await ApiHelpers.ReadAsync<StockItemDetailView>(
            await ApiHelpers.GetAsync(client, $"/api/v1/stock-items/{item.Id}", host.AccessToken));

        detail.PriceHistory.Should().ContainSingle();
        detail.PriceHistory[0].OldPurchasePrice.Should().Be(100m);
        detail.PriceHistory[0].NewPurchasePrice.Should().Be(120m);
        detail.PriceHistory[0].NewSalePrice.Should().Be(180m);
    }

    [Fact]
    public async Task Archived_items_leave_the_default_list()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(client);
        var item = await SeedItemAsync(client, host);

        var archive = await ApiHelpers.PostAsync(client, $"/api/v1/stock-items/{item.Id}/archive", new { }, host.AccessToken);
        archive.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ApiHelpers.ReadAsync<StockItemView>(archive)).IsArchived.Should().BeTrue();

        var active = await ApiHelpers.ReadAsync<StockPage>(
            await ApiHelpers.GetAsync(client, "/api/v1/stock-items", host.AccessToken));
        active.TotalCount.Should().Be(0);

        var archived = await ApiHelpers.ReadAsync<StockPage>(
            await ApiHelpers.GetAsync(client, "/api/v1/stock-items?archived=true", host.AccessToken));
        archived.TotalCount.Should().Be(1);
    }

    [Fact]
    public async Task Stock_in_raises_the_quantity_and_movements_keep_name_and_code()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(client);
        var item = await SeedItemAsync(client, host);

        var response = await ApiHelpers.PostAsync(client, "/api/v1/stock-in", new
        {
            supplierName = "Cairo Supplies",
            notes = "First delivery",
            updatePurchasePrice = false,
            lines = new[] { new { stockItemId = item.Id, quantity = 12m, unitCost = 100m } },
        }, host.AccessToken);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var document = await ApiHelpers.ReadAsync<StockInView>(response);
        document.Number.Should().Be("IN-000001");
        document.TotalCost.Should().Be(1200m);
        document.Status.Should().Be("Posted");
        document.Lines.Should().ContainSingle();
        document.Lines[0].ItemCode.Should().Be("A-1024");
        document.Lines[0].ItemName.Should().NotBeNullOrWhiteSpace();

        var page = await ApiHelpers.ReadAsync<StockPage>(
            await ApiHelpers.GetAsync(client, "/api/v1/stock-items", host.AccessToken));
        page.Items.Single().QuantityOnHand.Should().Be(12m);

        var movements = await ApiHelpers.ReadAsync<List<StockMovementView>>(
            await ApiHelpers.GetAsync(client, $"/api/v1/stock-items/{item.Id}/movements", host.AccessToken));

        movements.Should().ContainSingle();
        movements[0].Direction.Should().Be("In");
        movements[0].Quantity.Should().Be(12m);
        movements[0].ItemCode.Should().Be("A-1024");
        movements[0].ItemName.Should().Be("Engine oil"); // BR-2 snapshot
    }

    [Fact]
    public async Task Stock_in_can_update_the_purchase_price()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(client);
        var item = await SeedItemAsync(client, host);

        await ApiHelpers.PostAsync(client, "/api/v1/stock-in", new
        {
            updatePurchasePrice = true,
            lines = new[] { new { stockItemId = item.Id, quantity = 5m, unitCost = 130m } },
        }, host.AccessToken);

        var detail = await ApiHelpers.ReadAsync<StockItemDetailView>(
            await ApiHelpers.GetAsync(client, $"/api/v1/stock-items/{item.Id}", host.AccessToken));

        detail.Item.PurchasePrice.Should().Be(130m);
        detail.PriceHistory.Should().ContainSingle().Which.NewPurchasePrice.Should().Be(130m);
    }

    [Fact]
    public async Task Voiding_a_stock_in_restores_the_quantity_and_marks_the_document()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(client);
        var item = await SeedItemAsync(client, host);

        var created = await ApiHelpers.ReadAsync<StockInView>(await ApiHelpers.PostAsync(client, "/api/v1/stock-in", new
        {
            lines = new[] { new { stockItemId = item.Id, quantity = 7m, unitCost = 100m } },
        }, host.AccessToken));

        var voided = await ApiHelpers.PostAsync(client, $"/api/v1/stock-in/{created.Id}/void", new { }, host.AccessToken);
        voided.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ApiHelpers.ReadAsync<StockInView>(voided)).Status.Should().Be("Voided");

        var page = await ApiHelpers.ReadAsync<StockPage>(
            await ApiHelpers.GetAsync(client, "/api/v1/stock-items", host.AccessToken));
        page.Items.Single().QuantityOnHand.Should().Be(0m);

        var movements = await ApiHelpers.ReadAsync<List<StockMovementView>>(
            await ApiHelpers.GetAsync(client, $"/api/v1/stock-items/{item.Id}/movements", host.AccessToken));
        movements.Should().HaveCount(2);
        movements.Count(m => m.Direction == "Out").Should().Be(1);
    }

    [Fact]
    public async Task Staff_cannot_void_and_duplicate_codes_conflict()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(client);
        var staff = await ApiHelpers.CreateMemberAndLoginAsync(client, host, "staff2@nile.test");
        var item = await SeedItemAsync(client, host);

        var created = await ApiHelpers.ReadAsync<StockInView>(await ApiHelpers.PostAsync(client, "/api/v1/stock-in", new
        {
            lines = new[] { new { stockItemId = item.Id, quantity = 3m, unitCost = 100m } },
        }, host.AccessToken));

        var forbidden = await ApiHelpers.PostAsync(client, $"/api/v1/stock-in/{created.Id}/void", new { }, staff.AccessToken);
        forbidden.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var duplicate = await ApiHelpers.PostAsync(client, "/api/v1/stock-items", new
        {
            code = "A-1024",
            nameEn = "Duplicate code",
            unit = "piece",
            purchasePrice = 1m,
            salePrice = 2m,
            lowStockThreshold = 0m,
        }, host.AccessToken);

        duplicate.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ApiHelpers.ReadErrorAsync(duplicate)).Code.Should().Be("STOCK_CODE_DUPLICATE");
    }

    [Fact]
    public async Task Stock_items_are_isolated_between_workspaces()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var alpha = await ApiHelpers.CreateWorkspaceAsync(client, "Alpha Trading", "alpha@x.test");
        var beta = await ApiHelpers.CreateWorkspaceAsync(client, "Beta Trading", "beta@x.test");

        var alphaItem = await ApiHelpers.CreateStockItemAsync(client, alpha.AccessToken, "ALPHA-1", "Alpha item");

        var betaList = await ApiHelpers.ReadAsync<StockPage>(
            await ApiHelpers.GetAsync(client, "/api/v1/stock-items", beta.AccessToken));
        betaList.TotalCount.Should().Be(0);

        var crossRead = await ApiHelpers.GetAsync(client, $"/api/v1/stock-items/{alphaItem.Id}", beta.AccessToken);
        crossRead.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var crossSearch = await ApiHelpers.ReadAsync<StockPage>(
            await ApiHelpers.GetAsync(client, "/api/v1/stock-items?search=alpha", beta.AccessToken));
        crossSearch.TotalCount.Should().Be(0);
    }

    [Fact]
    public async Task Stock_in_requires_at_least_one_line()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(client);

        var response = await ApiHelpers.PostAsync(client, "/api/v1/stock-in", new
        {
            updatePurchasePrice = false,
            lines = Array.Empty<object>(),
        }, host.AccessToken);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ApiHelpers.ReadErrorAsync(response)).Code.Should().Be("VALIDATION_FAILED");
    }
}
