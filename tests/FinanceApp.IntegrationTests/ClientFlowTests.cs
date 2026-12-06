using System.Net;
using FluentAssertions;

namespace FinanceApp.IntegrationTests;

/// <summary>Phase 4: FR-CLI-1/2 through API-23/24.</summary>
public sealed class ClientFlowTests
{
    private static Task<HttpResponseMessage> CreateClient(
        HttpClient client,
        string token,
        string name,
        string phone,
        string? phone2 = null) =>
        ApiHelpers.PostAsync(client, "/api/v1/clients", new { name, phone, phone2, address = "Cairo", notes = (string?)null }, token);

    [Fact]
    public async Task Clients_require_a_name_and_a_phone()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(client);

        var noName = await ApiHelpers.PostAsync(client, "/api/v1/clients", new
        {
            name = "",
            phone = "01012345678",
        }, host.AccessToken);

        noName.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var error = await ApiHelpers.ReadErrorAsync(noName);
        error.Code.Should().Be("VALIDATION_FAILED");
        (await noName.Content.ReadAsStringAsync()).Should().Contain("name");

        var noPhone = await ApiHelpers.PostAsync(client, "/api/v1/clients", new
        {
            name = "Ahmed Mahmoud",
            phone = "",
        }, host.AccessToken);

        noPhone.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await noPhone.Content.ReadAsStringAsync()).Should().Contain("phone");
    }

    [Fact]
    public async Task Phone_numbers_are_normalized_and_unique()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(client);

        var first = await CreateClient(client, host.AccessToken, "Ahmed Mahmoud", "010 1234-5678");
        first.StatusCode.Should().Be(HttpStatusCode.Created);

        var created = await ApiHelpers.ReadAsync<ClientView>(first);
        created.Phone.Should().Be("01012345678"); // BR-9 normalization
        created.Balance.Should().Be(0m);

        var duplicate = await CreateClient(client, host.AccessToken, "Other Person", "01012345678");
        duplicate.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ApiHelpers.ReadErrorAsync(duplicate)).Code.Should().Be("CLIENT_PHONE_DUPLICATE");
    }

    [Fact]
    public async Task Clients_can_be_searched_by_name_or_phone()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(client);

        await CreateClient(client, host.AccessToken, "Ahmed Mahmoud", "01012345678");
        await CreateClient(client, host.AccessToken, "Sara Ali", "01198765432");

        var byName = await ApiHelpers.ReadAsync<ClientPageView>(
            await ApiHelpers.GetAsync(client, "/api/v1/clients?search=ahmed", host.AccessToken));
        byName.Items.Should().ContainSingle().Which.Name.Should().Be("Ahmed Mahmoud");

        var byPhone = await ApiHelpers.ReadAsync<ClientPageView>(
            await ApiHelpers.GetAsync(client, "/api/v1/clients?search=0119", host.AccessToken));
        byPhone.Items.Should().ContainSingle().Which.Name.Should().Be("Sara Ali");

        var all = await ApiHelpers.ReadAsync<ClientPageView>(
            await ApiHelpers.GetAsync(client, "/api/v1/clients", host.AccessToken));
        all.TotalCount.Should().Be(2);
    }

    [Fact]
    public async Task A_client_can_be_updated_but_not_to_an_existing_phone()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(client);

        var ahmed = await ApiHelpers.ReadAsync<ClientView>(
            await CreateClient(client, host.AccessToken, "Ahmed Mahmoud", "01012345678"));
        await CreateClient(client, host.AccessToken, "Sara Ali", "01198765432");

        var rename = await ApiHelpers.PutAsync(client, $"/api/v1/clients/{ahmed.Id}", new
        {
            name = "Ahmed M. Mahmoud",
            address = "Giza",
        }, host.AccessToken);

        rename.StatusCode.Should().Be(HttpStatusCode.OK);
        var updated = await ApiHelpers.ReadAsync<ClientView>(rename);
        updated.Name.Should().Be("Ahmed M. Mahmoud");
        updated.Address.Should().Be("Giza");

        var clash = await ApiHelpers.PutAsync(client, $"/api/v1/clients/{ahmed.Id}", new
        {
            phone = "011 9876-5432",
        }, host.AccessToken);

        clash.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ApiHelpers.ReadErrorAsync(clash)).Code.Should().Be("CLIENT_PHONE_DUPLICATE");
    }

    [Fact]
    public async Task Clients_are_isolated_between_workspaces()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var alpha = await ApiHelpers.CreateWorkspaceAsync(client, "Alpha Trading", "alpha@x.test");
        var beta = await ApiHelpers.CreateWorkspaceAsync(client, "Beta Trading", "beta@x.test");

        var ahmed = await ApiHelpers.ReadAsync<ClientView>(
            await CreateClient(client, alpha.AccessToken, "Ahmed Mahmoud", "01012345678"));

        var betaList = await ApiHelpers.ReadAsync<ClientPageView>(
            await ApiHelpers.GetAsync(client, "/api/v1/clients", beta.AccessToken));
        betaList.TotalCount.Should().Be(0);

        var crossRead = await ApiHelpers.GetAsync(client, $"/api/v1/clients/{ahmed.Id}", beta.AccessToken);
        crossRead.StatusCode.Should().Be(HttpStatusCode.NotFound);

        // The same phone number may exist in another workspace: uniqueness is per workspace (BR-9).
        var samePhoneElsewhere = await CreateClient(client, beta.AccessToken, "Ahmed Mahmoud", "01012345678");
        samePhoneElsewhere.StatusCode.Should().Be(HttpStatusCode.Created);
    }
}
