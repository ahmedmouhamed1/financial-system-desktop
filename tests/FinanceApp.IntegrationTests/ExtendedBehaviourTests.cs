using System.Net;
using FluentAssertions;

namespace FinanceApp.IntegrationTests;

/// <summary>
/// Behaviours that were implemented but not yet exercised: member lifecycle (FR-AUTH-5),
/// client filters (FR-CLI-2), overdue status (BR-8), ledger running balance (BR-5) and
/// isolation of sales/payments between workspaces (acceptance criterion 7).
/// </summary>
public sealed class ExtendedBehaviourTests
{
    private static DateOnly FutureDate(int days) => DateOnly.FromDateTime(DateTime.UtcNow.Date.AddDays(days));
    private static DateOnly PastDate(int days) => DateOnly.FromDateTime(DateTime.UtcNow.Date.AddDays(-days));

    [Fact]
    public async Task Disabling_a_member_blocks_login_and_enabling_restores_it()
    {
        await using var factory = new ApiFactory();
        using var http = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(http);
        var staff = await ApiHelpers.CreateMemberAndLoginAsync(http, host, "toggle@nile.test");

        var disable = await ApiHelpers.PatchAsync(http, $"/api/v1/users/{staff.User.Id}", new { isActive = false }, host.AccessToken);
        disable.StatusCode.Should().Be(HttpStatusCode.OK);

        var blocked = await ApiHelpers.PostAsync(http, "/api/v1/auth/login", new
        {
            workspaceCode = host.WorkspaceCode,
            email = "toggle@nile.test",
            password = "Passw0rd!",
        });
        blocked.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await ApiHelpers.ReadErrorAsync(blocked)).Code.Should().Be("USER_DISABLED");

        await ApiHelpers.PatchAsync(http, $"/api/v1/users/{staff.User.Id}", new { isActive = true }, host.AccessToken);

        var restored = await ApiHelpers.LoginAsync(http, host.WorkspaceCode, "toggle@nile.test", "Passw0rd!");
        restored.AccessToken.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Resetting_a_password_replaces_the_old_one()
    {
        await using var factory = new ApiFactory();
        using var http = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(http);
        var staff = await ApiHelpers.CreateMemberAndLoginAsync(http, host, "reset@nile.test");

        var reset = await ApiHelpers.PostAsync(http, $"/api/v1/users/{staff.User.Id}/reset-password", new
        {
            newPassword = "NewPassw0rd!",
        }, host.AccessToken);
        reset.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var oldPassword = await ApiHelpers.PostAsync(http, "/api/v1/auth/login", new
        {
            workspaceCode = host.WorkspaceCode,
            email = "reset@nile.test",
            password = "Passw0rd!",
        });
        oldPassword.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var newPassword = await ApiHelpers.LoginAsync(http, host.WorkspaceCode, "reset@nile.test", "NewPassw0rd!");
        newPassword.User.Email.Should().Be("reset@nile.test");
    }

    [Fact]
    public async Task Promoting_a_staff_member_grants_member_management()
    {
        await using var factory = new ApiFactory();
        using var http = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(http);
        var staff = await ApiHelpers.CreateMemberAndLoginAsync(http, host, "promote@nile.test");

        var before = await ApiHelpers.GetAsync(http, "/api/v1/users", staff.AccessToken);
        before.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var promote = await ApiHelpers.PatchAsync(http, $"/api/v1/users/{staff.User.Id}", new { role = "Admin" }, host.AccessToken);
        promote.StatusCode.Should().Be(HttpStatusCode.OK);

        // The old token still carries the old role, so sign in again to pick up the new claim.
        var promoted = await ApiHelpers.LoginAsync(http, host.WorkspaceCode, "promote@nile.test", "Passw0rd!");
        var after = await ApiHelpers.GetAsync(http, "/api/v1/users", promoted.AccessToken);
        after.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Client_filters_by_balance_and_overdue()
    {
        await using var factory = new ApiFactory();
        using var http = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(http);
        var item = await ApiHelpers.CreateStockItemAsync(http, host.AccessToken, salePrice: 100m);
        await ApiHelpers.StockInAsync(http, host.AccessToken, item.Id, 10m);

        var settled = await ApiHelpers.CreateClientAsync(http, host.AccessToken, "Settled Customer", "01000000001");
        var owing = await ApiHelpers.CreateClientAsync(http, host.AccessToken, "Owing Customer", "01000000002");

        await ApiHelpers.SellAsync(http, host.AccessToken, settled.Id, item.Id, 1m, null, 100m);
        await ApiHelpers.SellAsync(
            http, host.AccessToken, owing.Id, item.Id, 1m, null, 0m,
            new { type = "single", firstDueDate = PastDate(2).ToString("yyyy-MM-dd") });

        var withBalance = await ApiHelpers.ReadAsync<ClientPageView>(
            await ApiHelpers.GetAsync(http, "/api/v1/clients?hasBalance=true", host.AccessToken));
        withBalance.Items.Should().ContainSingle().Which.Name.Should().Be("Owing Customer");

        var overdue = await ApiHelpers.ReadAsync<ClientPageView>(
            await ApiHelpers.GetAsync(http, "/api/v1/clients?overdue=true", host.AccessToken));
        overdue.Items.Should().ContainSingle().Which.Name.Should().Be("Owing Customer");

        var all = await ApiHelpers.ReadAsync<ClientPageView>(
            await ApiHelpers.GetAsync(http, "/api/v1/clients", host.AccessToken));
        all.TotalCount.Should().Be(2);
    }

    [Fact]
    public async Task A_past_due_installment_is_reported_overdue()
    {
        // BR-8: status is computed on read.
        await using var factory = new ApiFactory();
        using var http = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(http);
        var item = await ApiHelpers.CreateStockItemAsync(http, host.AccessToken, salePrice: 100m);
        await ApiHelpers.StockInAsync(http, host.AccessToken, item.Id, 10m);
        var client = await ApiHelpers.CreateClientAsync(http, host.AccessToken);

        await ApiHelpers.SellAsync(
            http, host.AccessToken, client.Id, item.Id, 2m, null, 0m,
            new { type = "single", firstDueDate = PastDate(3).ToString("yyyy-MM-dd") });

        var schedule = await ApiHelpers.ReadAsync<List<ClientScheduleItemView>>(
            await ApiHelpers.GetAsync(http, $"/api/v1/clients/{client.Id}/schedule", host.AccessToken));

        schedule.Should().ContainSingle();
        schedule[0].Status.Should().Be("Overdue");

        var summary = await ApiHelpers.ReadAsync<ClientSummaryView>(
            await ApiHelpers.GetAsync(http, $"/api/v1/clients/{client.Id}", host.AccessToken));
        summary.OverdueAmount.Should().Be(200m);
        summary.Balance.Should().Be(200m);
    }

    [Fact]
    public async Task Ledger_running_balance_is_consistent_with_the_summary()
    {
        await using var factory = new ApiFactory();
        using var http = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(http);
        var item = await ApiHelpers.CreateStockItemAsync(http, host.AccessToken, salePrice: 100m);
        await ApiHelpers.StockInAsync(http, host.AccessToken, item.Id, 10m);
        var client = await ApiHelpers.CreateClientAsync(http, host.AccessToken);

        await ApiHelpers.SellAsync(
            http, host.AccessToken, client.Id, item.Id, 3m, null, 100m,
            new { type = "single", firstDueDate = FutureDate(20).ToString("yyyy-MM-dd") });
        await ApiHelpers.SellAsync(
            http, host.AccessToken, client.Id, item.Id, 2m, null, 50m,
            new { type = "single", firstDueDate = FutureDate(25).ToString("yyyy-MM-dd") });
        await ApiHelpers.PostAsync(http, $"/api/v1/clients/{client.Id}/payments", new
        {
            amount = 40m,
            date = (DateTime?)null,
            method = "Cash",
            note = (string?)null,
        }, host.AccessToken);

        var ledger = await ApiHelpers.ReadAsync<LedgerPageView>(
            await ApiHelpers.GetAsync(http, $"/api/v1/clients/{client.Id}/ledger", host.AccessToken));

        // Newest first: the newest running balance must equal the summary balance.
        var summary = await ApiHelpers.ReadAsync<ClientSummaryView>(
            await ApiHelpers.GetAsync(http, $"/api/v1/clients/{client.Id}", host.AccessToken));

        ledger.Items.First().BalanceAfter.Should().Be(summary.Balance);

        // Replaying the log oldest-first must reproduce every running balance.
        var running = 0m;
        foreach (var entry in ledger.Items.Reverse())
        {
            running += entry.Debit - entry.Credit;
            entry.BalanceAfter.Should().Be(running);
        }

        summary.Balance.Should().Be(500m - 150m - 40m);
    }

    [Fact]
    public async Task Sales_and_payments_are_isolated_between_workspaces()
    {
        await using var factory = new ApiFactory();
        using var http = factory.CreateClient();

        var alpha = await ApiHelpers.CreateWorkspaceAsync(http, "Alpha Trading", "alpha@x.test");
        var beta = await ApiHelpers.CreateWorkspaceAsync(http, "Beta Trading", "beta@x.test");

        var alphaClient = await ApiHelpers.CreateClientAsync(http, alpha.AccessToken, "Alpha Customer", "01011111111");
        var alphaItem = await ApiHelpers.CreateStockItemAsync(http, alpha.AccessToken, "ALPHA-9", "Alpha item", salePrice: 100m);
        await ApiHelpers.StockInAsync(http, alpha.AccessToken, alphaItem.Id, 5m);
        var sale = await ApiHelpers.SellAsync(http, alpha.AccessToken, alphaClient.Id, alphaItem.Id, 1m, null, 100m);

        (await ApiHelpers.GetAsync(http, $"/api/v1/sales/{sale.Id}", beta.AccessToken))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ApiHelpers.GetAsync(http, $"/api/v1/clients/{alphaClient.Id}", beta.AccessToken))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ApiHelpers.GetAsync(http, $"/api/v1/clients/{alphaClient.Id}/ledger", beta.AccessToken))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ApiHelpers.GetAsync(http, $"/api/v1/stock-items/{alphaItem.Id}", beta.AccessToken))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);

        var betaSales = await ApiHelpers.ReadAsync<SalePageView>(
            await ApiHelpers.GetAsync(http, "/api/v1/sales", beta.AccessToken));
        betaSales.TotalCount.Should().Be(0);
    }

    [Fact]
    public async Task A_stale_stock_edit_is_rejected_with_409()
    {
        // BR-10: the client echoes the version it loaded; a stale version must not overwrite a newer edit.
        await using var factory = new ApiFactory();
        using var http = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(http);
        var item = await ApiHelpers.CreateStockItemAsync(http, host.AccessToken);
        item.Version.Should().Be(0);

        var first = await ApiHelpers.PutAsync(http, $"/api/v1/stock-items/{item.Id}", new
        {
            nameEn = "Renamed once",
            expectedVersion = 0,
        }, host.AccessToken);

        first.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ApiHelpers.ReadAsync<StockItemView>(first)).Version.Should().Be(1);

        var stale = await ApiHelpers.PutAsync(http, $"/api/v1/stock-items/{item.Id}", new
        {
            nameEn = "Renamed twice",
            expectedVersion = 0,
        }, host.AccessToken);

        stale.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var conflict = await ApiHelpers.ReadErrorAsync(stale);
        conflict.Code.Should().Be("CONCURRENCY_CONFLICT");

        var fresh = await ApiHelpers.PutAsync(http, $"/api/v1/stock-items/{item.Id}", new
        {
            nameEn = "Renamed twice",
            expectedVersion = 1,
        }, host.AccessToken);

        fresh.StatusCode.Should().Be(HttpStatusCode.OK);
        var updated = await ApiHelpers.ReadAsync<StockItemView>(fresh);
        updated.NameEn.Should().Be("Renamed twice");
        updated.Version.Should().Be(2);
    }

    [Fact]
    public async Task Voiding_twice_is_rejected()
    {
        await using var factory = new ApiFactory();
        using var http = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(http);
        var item = await ApiHelpers.CreateStockItemAsync(http, host.AccessToken);
        await ApiHelpers.StockInAsync(http, host.AccessToken, item.Id, 5m);
        var client = await ApiHelpers.CreateClientAsync(http, host.AccessToken);

        var sale = await ApiHelpers.SellAsync(http, host.AccessToken, client.Id, item.Id, 1m, null, 0m,
            new { type = "single", firstDueDate = FutureDate(10).ToString("yyyy-MM-dd") });

        var first = await ApiHelpers.PostAsync(http, $"/api/v1/sales/{sale.Id}/void", new { }, host.AccessToken);
        first.StatusCode.Should().Be(HttpStatusCode.OK);

        var second = await ApiHelpers.PostAsync(http, $"/api/v1/sales/{sale.Id}/void", new { }, host.AccessToken);
        second.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await ApiHelpers.ReadErrorAsync(second)).Code.Should().Be("DOCUMENT_ALREADY_VOIDED");
    }
}
