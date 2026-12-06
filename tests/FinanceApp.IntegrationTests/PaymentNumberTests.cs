using System.Net;
using System.Text.Json;
using FluentAssertions;

namespace FinanceApp.IntegrationTests;

/// <summary>Payments carry a serial number (PY-000001...) used for the saved PDF receipt.</summary>
public sealed class PaymentNumberTests
{
    [Fact]
    public async Task Payments_are_numbered_in_sequence_and_the_ledger_shows_the_number()
    {
        await using var factory = new ApiFactory();
        using var http = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(http);
        var client = await ApiHelpers.CreateClientAsync(http, host.AccessToken);

        async Task<string> PayAsync(decimal amount)
        {
            var response = await ApiHelpers.PostAsync(http, $"/api/v1/clients/{client.Id}/payments", new
            {
                amount,
                method = "Cash",
            }, host.AccessToken);
            var body = await response.Content.ReadAsStringAsync();
            response.StatusCode.Should().Be(HttpStatusCode.Created, body);
            return JsonDocument.Parse(body).RootElement.GetProperty("number").GetString()!;
        }

        (await PayAsync(50m)).Should().Be("PY-000001");
        (await PayAsync(25m)).Should().Be("PY-000002");

        var ledger = await (await ApiHelpers.GetAsync(http, $"/api/v1/clients/{client.Id}/ledger", host.AccessToken)).Content.ReadAsStringAsync();
        ledger.Should().Contain("PY-000002");
    }
}
