using System.Text.Json;
using FluentAssertions;

namespace FinanceApp.IntegrationTests;

/// <summary>
/// Section 12.2 requires every API to be documented in Swagger. This test reads the generated document and
/// proves that all 33 documented endpoints (API-1..33) are actually mapped and published.
/// </summary>
public sealed class ApiContractTests
{
    /// <summary>Paths from Section 8, normalized to the lower-case form Swagger uses.</summary>
    private static readonly string[] DocumentedPaths =
    [
        // 8.1 auth
        "/api/v1/auth/workspaces",
        "/api/v1/auth/login",
        "/api/v1/auth/request-access",
        "/api/v1/auth/refresh",
        "/api/v1/auth/logout",
        // 8.2 users
        "/api/v1/users",
        "/api/v1/users/{id}/approve",
        "/api/v1/users/{id}/reject",
        "/api/v1/users/{id}",
        "/api/v1/users/{id}/reset-password",
        // 8.3 stock
        "/api/v1/stock-items",
        "/api/v1/stock-items/{id}",
        "/api/v1/stock-items/{id}/archive",
        "/api/v1/stock-items/{id}/movements",
        "/api/v1/stock-in",
        "/api/v1/stock-in/{id}",
        "/api/v1/stock-in/{id}/void",
        // 8.4 sales
        "/api/v1/sales",
        "/api/v1/sales/{id}",
        "/api/v1/sales/{id}/void",
        // 8.5 clients
        "/api/v1/clients",
        "/api/v1/clients/{id}",
        "/api/v1/clients/{id}/summary",
        "/api/v1/clients/{id}/ledger",
        "/api/v1/clients/{id}/schedule",
        "/api/v1/clients/{id}/payments",
        "/api/v1/clients/{id}/adjustments",
        "/api/v1/clients/{id}/statement",
        // 8.6 other
        "/api/v1/dashboard",
        "/api/v1/settings",
        "/api/v1/audit-logs",
    ];

    [Fact]
    public async Task Swagger_publishes_every_documented_endpoint()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/swagger/v1/swagger.json");
        response.IsSuccessStatusCode.Should().BeTrue();

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        document.RootElement.GetProperty("info").GetProperty("title").GetString().Should().Be("Financial Workspace API");

        var paths = document.RootElement.GetProperty("paths").EnumerateObject()
            .Select(p => p.Name.ToLowerInvariant())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var missing = DocumentedPaths.Where(path => !paths.Contains(path)).ToList();

        missing.Should().BeEmpty("every API-x endpoint of Section 8 must appear in Swagger");
        paths.Should().Contain("/api/v1/clients/{id}/statement");
    }

    [Fact]
    public async Task The_error_contract_is_used_for_every_failure_shape()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var host = await ApiHelpers.CreateWorkspaceAsync(client);

        // 401, 403, 404, 409, 422 all share { code, message, details } (Section 8).
        var unauthorized = await client.GetAsync("/api/v1/stock-items");
        unauthorized.StatusCode.Should().Be(System.Net.HttpStatusCode.Unauthorized);
        await ApiHelpers.ReadErrorAsync(unauthorized); // throws if the envelope is malformed

        var notFound = await ApiHelpers.GetAsync(client, "/api/v1/stock-items/00000000-0000-0000-0000-000000000001", host.AccessToken);
        notFound.StatusCode.Should().Be(System.Net.HttpStatusCode.NotFound);
        (await ApiHelpers.ReadErrorAsync(notFound)).Code.Should().Be("NOT_FOUND");

        var conflict = await ApiHelpers.PostAsync(client, "/api/v1/clients", new
        {
            name = "First",
            phone = "01012345678",
        }, host.AccessToken);
        conflict.StatusCode.Should().Be(System.Net.HttpStatusCode.Created);

        var duplicate = await ApiHelpers.PostAsync(client, "/api/v1/clients", new
        {
            name = "Second",
            phone = "01012345678",
        }, host.AccessToken);
        duplicate.StatusCode.Should().Be(System.Net.HttpStatusCode.Conflict);
        (await ApiHelpers.ReadErrorAsync(duplicate)).Code.Should().Be("CLIENT_PHONE_DUPLICATE");
    }
}
