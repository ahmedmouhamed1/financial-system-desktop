using System.Net;
using FluentAssertions;

namespace FinanceApp.IntegrationTests;

/// <summary>
/// Phase 5: FR-OUT-1..6 and FR-CLI-3..5 through API-20..29.
/// Acceptance criteria 1..4 of the documentation are asserted here.
/// </summary>
public sealed class SalesFlowTests
{
    private static DateOnly FutureDate(int days) => DateOnly.FromDateTime(DateTime.UtcNow.Date.AddDays(days));

    private static object Installments(DateOnly firstDue, int count, string interval = "monthly") =>
        new { type = "installments", firstDueDate = firstDue.ToString("yyyy-MM-dd"), count, interval };

    private static object SingleDue(DateOnly due) =>
        new { type = "single", firstDueDate = due.ToString("yyyy-MM-dd"), count = (int?)null, interval = (string?)null };

    /// <summary>Workspace + client + stocked item, ready to sell.</summary>
    private static async Task<(AuthSession host, ClientView client, StockItemView item)> SeedAsync(
        HttpClient http,
        decimal stock = 10m,
        decimal salePrice = 100m)
    {
        var host = await ApiHelpers.CreateWorkspaceAsync(http);
        var client = await ApiHelpers.CreateClientAsync(http, host.AccessToken);
        var item = await ApiHelpers.CreateStockItemAsync(http, host.AccessToken, salePrice: salePrice);
        await ApiHelpers.StockInAsync(http, host.AccessToken, item.Id, stock);
        return (host, client, item);
    }

    [Fact]
    public async Task A_paid_sale_reduces_stock_and_balances_the_ledger()
    {
        await using var factory = new ApiFactory();
        using var http = factory.CreateClient();
        var (host, client, item) = await SeedAsync(http);

        var sale = await ApiHelpers.SellAsync(http, host.AccessToken, client.Id, item.Id, 4m, null, 400m);

        sale.Total.Should().Be(400m);
        sale.Remaining.Should().Be(0m);
        sale.Schedule.Should().BeEmpty();
        sale.Status.Should().Be("Posted");

        var items = await ApiHelpers.ReadAsync<StockPage>(
            await ApiHelpers.GetAsync(http, "/api/v1/stock-items", host.AccessToken));
        items.Items.Single().QuantityOnHand.Should().Be(6m);

        var summary = await ApiHelpers.ReadAsync<ClientSummaryView>(
            await ApiHelpers.GetAsync(http, $"/api/v1/clients/{client.Id}", host.AccessToken));
        summary.Balance.Should().Be(0m);
        summary.TotalPurchases.Should().Be(400m);
        summary.TotalPaid.Should().Be(400m);

        var ledger = await ApiHelpers.ReadAsync<LedgerPageView>(
            await ApiHelpers.GetAsync(http, $"/api/v1/clients/{client.Id}/ledger", host.AccessToken));
        ledger.Items.Should().HaveCount(2);
        ledger.Items.Should().Contain(e => e.Debit == 400m);
        ledger.Items.Should().Contain(e => e.Credit == 400m);

        var saleRow = ledger.Items.Single(e => e.Debit == 400m);
        saleRow.Items.Should().ContainSingle().Which.Should().Contain("A-1024");
    }

    [Fact]
    public async Task Selling_more_than_available_returns_422_and_changes_nothing()
    {
        // Acceptance criterion 1.
        await using var factory = new ApiFactory();
        using var http = factory.CreateClient();
        var (host, client, item) = await SeedAsync(http, stock: 3m);

        var response = await ApiHelpers.PostAsync(http, "/api/v1/sales", new
        {
            clientId = client.Id,
            lines = new[] { new { stockItemId = item.Id, quantity = 5m, unitPrice = (decimal?)null } },
            discount = 0m,
            paidNow = 0m,
            paymentMethod = "Cash",
            plan = (object?)null,
        }, host.AccessToken);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await ApiHelpers.ReadErrorAsync(response)).Code.Should().Be("STOCK_INSUFFICIENT");

        var items = await ApiHelpers.ReadAsync<StockPage>(
            await ApiHelpers.GetAsync(http, "/api/v1/stock-items", host.AccessToken));
        items.Items.Single().QuantityOnHand.Should().Be(3m);

        var sales = await ApiHelpers.ReadAsync<SalePageView>(
            await ApiHelpers.GetAsync(http, "/api/v1/sales", host.AccessToken));
        sales.TotalCount.Should().Be(0);

        var summary = await ApiHelpers.ReadAsync<ClientSummaryView>(
            await ApiHelpers.GetAsync(http, $"/api/v1/clients/{client.Id}", host.AccessToken));
        summary.Balance.Should().Be(0m);
    }

    [Fact]
    public async Task Installments_split_the_remaining_amount_with_the_last_absorbing_rounding()
    {
        // Acceptance criterion 2.
        await using var factory = new ApiFactory();
        using var http = factory.CreateClient();
        var (host, client, item) = await SeedAsync(http, stock: 20m, salePrice: 100m);

        var sale = await ApiHelpers.SellAsync(
            http, host.AccessToken, client.Id, item.Id, 10m, null, 0m, Installments(FutureDate(10), 3));

        sale.Total.Should().Be(1000m);
        sale.Remaining.Should().Be(1000m);
        sale.Schedule.Should().HaveCount(3);
        sale.Schedule.Select(s => s.Amount).Should().Equal(333.33m, 333.33m, 333.34m);
        sale.Schedule.Sum(s => s.Amount).Should().Be(1000m);
        sale.Schedule.Select(s => s.Status).Should().OnlyContain(s => s == "Upcoming");

        var summary = await ApiHelpers.ReadAsync<ClientSummaryView>(
            await ApiHelpers.GetAsync(http, $"/api/v1/clients/{client.Id}", host.AccessToken));
        summary.Balance.Should().Be(1000m);
        summary.NextDueAmount.Should().Be(333.33m);
    }

    [Fact]
    public async Task A_payment_covers_the_oldest_installment_first()
    {
        // Acceptance criterion 3.
        await using var factory = new ApiFactory();
        using var http = factory.CreateClient();
        var (host, client, item) = await SeedAsync(http, stock: 20m);

        var sale = await ApiHelpers.SellAsync(
            http, host.AccessToken, client.Id, item.Id, 6m, null, 0m, Installments(FutureDate(10), 2));
        sale.Schedule.Select(s => s.Amount).Should().Equal(300m, 300m);

        var payment = await ApiHelpers.PostAsync(http, $"/api/v1/clients/{client.Id}/payments", new
        {
            amount = 400m,
            date = (DateTime?)null,
            method = "Cash",
            note = "part payment",
        }, host.AccessToken);

        payment.StatusCode.Should().Be(HttpStatusCode.Created);
        var recorded = await ApiHelpers.ReadAsync<PaymentView>(payment);
        recorded.Amount.Should().Be(400m);
        recorded.Allocations.Should().HaveCount(2);
        recorded.Allocations.Sum(a => a.Amount).Should().Be(400m);

        var schedule = await ApiHelpers.ReadAsync<List<ClientScheduleItemView>>(
            await ApiHelpers.GetAsync(http, $"/api/v1/clients/{client.Id}/schedule", host.AccessToken));

        schedule[0].Status.Should().Be("Paid");
        schedule[0].PaidAmount.Should().Be(300m);
        schedule[1].Status.Should().Be("Partial");
        schedule[1].PaidAmount.Should().Be(100m);

        var summary = await ApiHelpers.ReadAsync<ClientSummaryView>(
            await ApiHelpers.GetAsync(http, $"/api/v1/clients/{client.Id}", host.AccessToken));
        summary.Balance.Should().Be(200m); // 600 owed - 400 paid
    }

    [Fact]
    public async Task Voiding_a_sale_restores_stock_reverses_the_ledger_and_removes_the_schedule()
    {
        // Acceptance criterion 4.
        await using var factory = new ApiFactory();
        using var http = factory.CreateClient();
        var (host, client, item) = await SeedAsync(http, stock: 10m);

        var sale = await ApiHelpers.SellAsync(
            http, host.AccessToken, client.Id, item.Id, 5m, null, 100m, SingleDue(FutureDate(20)));

        var voided = await ApiHelpers.PostAsync(http, $"/api/v1/sales/{sale.Id}/void", new { }, host.AccessToken);
        voided.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ApiHelpers.ReadAsync<SaleView>(voided)).Status.Should().Be("Voided");

        var items = await ApiHelpers.ReadAsync<StockPage>(
            await ApiHelpers.GetAsync(http, "/api/v1/stock-items", host.AccessToken));
        items.Items.Single().QuantityOnHand.Should().Be(10m);

        var schedule = await ApiHelpers.ReadAsync<List<ClientScheduleItemView>>(
            await ApiHelpers.GetAsync(http, $"/api/v1/clients/{client.Id}/schedule", host.AccessToken));
        schedule.Should().BeEmpty();

        var ledger = await ApiHelpers.ReadAsync<LedgerPageView>(
            await ApiHelpers.GetAsync(http, $"/api/v1/clients/{client.Id}/ledger", host.AccessToken));
        ledger.Items.Should().Contain(e => e.Type == "Void" && e.Credit == sale.Total);

        var summary = await ApiHelpers.ReadAsync<ClientSummaryView>(
            await ApiHelpers.GetAsync(http, $"/api/v1/clients/{client.Id}", host.AccessToken));

        // BR-5: the 500 debt is reversed, while the 100 already paid stays on the account as credit
        // (shown as "Credit" in the UI), so the balance is -100 rather than zero.
        summary.Balance.Should().Be(-100m);
        summary.TotalPurchases.Should().Be(500m);
    }

    [Fact]
    public async Task Staff_cannot_override_the_unit_price_by_default()
    {
        await using var factory = new ApiFactory();
        using var http = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(http);
        var client = await ApiHelpers.CreateClientAsync(http, host.AccessToken);
        var item = await ApiHelpers.CreateStockItemAsync(http, host.AccessToken, salePrice: 100m);
        await ApiHelpers.StockInAsync(http, host.AccessToken, item.Id, 10m);
        var staff = await ApiHelpers.CreateMemberAndLoginAsync(http, host, "seller@nile.test");

        var atListPrice = await ApiHelpers.SellAsync(http, staff.AccessToken, client.Id, item.Id, 1m, 100m, 100m);
        atListPrice.Total.Should().Be(100m);

        var discounted = await ApiHelpers.PostAsync(http, "/api/v1/sales", new
        {
            clientId = client.Id,
            lines = new[] { new { stockItemId = item.Id, quantity = 1m, unitPrice = 80m } },
            discount = 0m,
            paidNow = 80m,
            paymentMethod = "Cash",
            plan = (object?)null,
        }, staff.AccessToken);

        discounted.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Adjustments_need_an_admin_and_a_reason()
    {
        await using var factory = new ApiFactory();
        using var http = factory.CreateClient();
        var (host, client, _) = await SeedAsync(http);
        var staff = await ApiHelpers.CreateMemberAndLoginAsync(http, host, "accountant@nile.test");

        var forbidden = await ApiHelpers.PostAsync(http, $"/api/v1/clients/{client.Id}/adjustments", new
        {
            type = "debit",
            amount = 50m,
            reason = "Damaged goods",
        }, staff.AccessToken);
        forbidden.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var noReason = await ApiHelpers.PostAsync(http, $"/api/v1/clients/{client.Id}/adjustments", new
        {
            type = "debit",
            amount = 50m,
            reason = "",
        }, host.AccessToken);
        noReason.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var applied = await ApiHelpers.PostAsync(http, $"/api/v1/clients/{client.Id}/adjustments", new
        {
            type = "debit",
            amount = 50m,
            reason = "Damaged goods",
        }, host.AccessToken);
        applied.StatusCode.Should().Be(HttpStatusCode.Created);

        var summary = await ApiHelpers.ReadAsync<ClientSummaryView>(
            await ApiHelpers.GetAsync(http, $"/api/v1/clients/{client.Id}", host.AccessToken));
        summary.Balance.Should().Be(50m);
    }

    [Fact]
    public async Task A_single_due_date_creates_one_installment()
    {
        await using var factory = new ApiFactory();
        using var http = factory.CreateClient();
        var (host, client, item) = await SeedAsync(http, stock: 10m);

        var due = FutureDate(45);
        var sale = await ApiHelpers.SellAsync(http, host.AccessToken, client.Id, item.Id, 2m, null, 50m, SingleDue(due));

        sale.Total.Should().Be(200m);
        sale.Schedule.Should().ContainSingle();
        sale.Schedule[0].Amount.Should().Be(150m);
        sale.Schedule[0].DueDate.Should().Be(due);
        sale.Schedule[0].Status.Should().Be("Upcoming");
    }

    [Fact]
    public async Task Discount_cannot_exceed_the_subtotal()
    {
        await using var factory = new ApiFactory();
        using var http = factory.CreateClient();
        var (host, client, item) = await SeedAsync(http, stock: 10m);

        var response = await ApiHelpers.PostAsync(http, "/api/v1/sales", new
        {
            clientId = client.Id,
            lines = new[] { new { stockItemId = item.Id, quantity = 1m, unitPrice = (decimal?)null } },
            discount = 500m,
            paidNow = 0m,
            paymentMethod = "Cash",
            plan = SingleDue(FutureDate(10)),
        }, host.AccessToken);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await ApiHelpers.ReadErrorAsync(response)).Code.Should().Be("DISCOUNT_EXCEEDS_SUBTOTAL");
    }
}
