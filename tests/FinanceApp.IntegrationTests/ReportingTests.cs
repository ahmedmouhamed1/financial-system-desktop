using System.Net;
using FluentAssertions;

namespace FinanceApp.IntegrationTests;

/// <summary>Phase 6: FR-DASH, FR-SET, FR-AUD through API-30..33.</summary>
public sealed class ReportingTests
{
    private static DateOnly FutureDate(int days) => DateOnly.FromDateTime(DateTime.UtcNow.Date.AddDays(days));

    [Fact]
    public async Task Dashboard_numbers_agree_with_stock_and_the_ledger()
    {
        await using var factory = new ApiFactory();
        using var http = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(http);
        var client = await ApiHelpers.CreateClientAsync(http, host.AccessToken);
        var item = await ApiHelpers.CreateStockItemAsync(http, host.AccessToken, purchasePrice: 100m, salePrice: 150m);
        await ApiHelpers.StockInAsync(http, host.AccessToken, item.Id, 10m);

        // Paid sale: 2 x 150 = 300.
        await ApiHelpers.SellAsync(http, host.AccessToken, client.Id, item.Id, 2m, null, 300m);

        var dashboard = await ApiHelpers.ReadAsync<DashboardView>(
            await ApiHelpers.GetAsync(http, "/api/v1/dashboard", host.AccessToken));

        dashboard.StockValueAtCost.Should().Be(800m); // 8 left x 100 purchase price
        dashboard.TodaySales.Should().Be(300m);
        dashboard.TotalReceivables.Should().Be(0m);
        dashboard.ItemsBelowThreshold.Should().Be(0);
        dashboard.SalesLast30Days.Should().HaveCount(30);
        dashboard.SalesLast30Days.Sum(p => p.Total).Should().Be(300m);

        // Credit sale: 100 unpaid with a due date inside the next seven days.
        await ApiHelpers.SellAsync(
            http, host.AccessToken, client.Id, item.Id, 1m, null, 0m,
            new { type = "single", firstDueDate = FutureDate(3).ToString("yyyy-MM-dd") });

        var afterCredit = await ApiHelpers.ReadAsync<DashboardView>(
            await ApiHelpers.GetAsync(http, "/api/v1/dashboard", host.AccessToken));

        afterCredit.TotalReceivables.Should().Be(150m);
        afterCredit.DueInNextSevenDays.Should().ContainSingle();
        afterCredit.DueInNextSevenDays[0].ClientName.Should().Be("Ahmed Mahmoud");
        afterCredit.DueInNextSevenDays[0].Outstanding.Should().Be(150m);
    }

    [Fact]
    public async Task Low_stock_items_are_counted()
    {
        await using var factory = new ApiFactory();
        using var http = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(http);

        var item = await ApiHelpers.CreateStockItemAsync(http, host.AccessToken, purchasePrice: 10m, salePrice: 20m, lowStockThreshold: 5m);
        await ApiHelpers.StockInAsync(http, host.AccessToken, item.Id, 2m);

        var dashboard = await ApiHelpers.ReadAsync<DashboardView>(
            await ApiHelpers.GetAsync(http, "/api/v1/dashboard", host.AccessToken));

        dashboard.ItemsBelowThreshold.Should().Be(1);
        dashboard.StockValueAtCost.Should().Be(20m);
    }

    [Fact]
    public async Task Settings_can_be_read_and_changed_only_by_admins()
    {
        await using var factory = new ApiFactory();
        using var http = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(http);
        var staff = await ApiHelpers.CreateMemberAndLoginAsync(http, host, "settings-staff@nile.test");

        var initial = await ApiHelpers.ReadAsync<SettingsView>(
            await ApiHelpers.GetAsync(http, "/api/v1/settings", host.AccessToken));
        initial.Language.Should().Be("en");
        initial.AllowStaffPriceOverride.Should().BeFalse();

        var updated = await ApiHelpers.PutAsync(http, "/api/v1/settings", new
        {
            language = "ar",
            allowStaffPriceOverride = true,
            currencyCode = "USD",
            currencySymbol = "$",
        }, host.AccessToken);

        updated.StatusCode.Should().Be(HttpStatusCode.OK);
        var settings = await ApiHelpers.ReadAsync<SettingsView>(updated);
        settings.Language.Should().Be("ar");
        settings.AllowStaffPriceOverride.Should().BeTrue();
        settings.CurrencyCode.Should().Be("USD");

        var forbidden = await ApiHelpers.PutAsync(http, "/api/v1/settings", new { language = "en" }, staff.AccessToken);
        forbidden.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Audit_log_lists_actions_and_is_admin_only()
    {
        await using var factory = new ApiFactory();
        using var http = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(http);
        var client = await ApiHelpers.CreateClientAsync(http, host.AccessToken);
        var item = await ApiHelpers.CreateStockItemAsync(http, host.AccessToken);
        await ApiHelpers.StockInAsync(http, host.AccessToken, item.Id, 5m);
        await ApiHelpers.SellAsync(http, host.AccessToken, client.Id, item.Id, 1m, null, 150m);
        var staff = await ApiHelpers.CreateMemberAndLoginAsync(http, host, "audit-staff@nile.test");

        var page = await ApiHelpers.ReadAsync<AuditPageView>(
            await ApiHelpers.GetAsync(http, "/api/v1/audit-logs", host.AccessToken));

        page.TotalCount.Should().BeGreaterThan(0);
        page.Items.Should().Contain(a => a.Action == "StockIn");
        page.Items.Should().Contain(a => a.Action == "Sale");
        page.Items.Should().Contain(a => a.Action == "Login");
        page.Items.Should().OnlyContain(a => a.EntityType != string.Empty);

        var filtered = await ApiHelpers.ReadAsync<AuditPageView>(
            await ApiHelpers.GetAsync(http, "/api/v1/audit-logs?type=Sale", host.AccessToken));
        filtered.Items.Should().OnlyContain(a => a.Action == "Sale");

        var forbidden = await ApiHelpers.GetAsync(http, "/api/v1/audit-logs", staff.AccessToken);
        forbidden.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task The_client_statement_is_exported_as_csv()
    {
        await using var factory = new ApiFactory();
        using var http = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(http);
        var client = await ApiHelpers.CreateClientAsync(http, host.AccessToken);
        var item = await ApiHelpers.CreateStockItemAsync(http, host.AccessToken);
        await ApiHelpers.StockInAsync(http, host.AccessToken, item.Id, 5m);
        await ApiHelpers.SellAsync(http, host.AccessToken, client.Id, item.Id, 1m, null, 0m,
            new { type = "single", firstDueDate = FutureDate(5).ToString("yyyy-MM-dd") });

        var response = await ApiHelpers.GetAsync(http, $"/api/v1/clients/{client.Id}/statement?format=csv", host.AccessToken);
        response.IsSuccessStatusCode.Should().BeTrue();
        response.Content.Headers.ContentType!.MediaType.Should().Be("text/csv");

        var csv = await response.Content.ReadAsStringAsync();
        csv.Should().Contain("Date,Type,Reference");
        csv.Should().Contain("Sale");

        var unsupported = await ApiHelpers.GetAsync(
            http, $"/api/v1/clients/{client.Id}/statement?format=pdf", host.AccessToken);
        unsupported.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await ApiHelpers.ReadErrorAsync(unsupported)).Code.Should().Be("EXPORT_FORMAT_UNSUPPORTED");
    }
}
