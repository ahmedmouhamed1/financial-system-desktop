using System.Net;
using FluentAssertions;

namespace FinanceApp.IntegrationTests;

/// <summary>Phase 1 acceptance: the desktop client checks GET /health before showing the login screen.</summary>
public sealed class ApiSmokeTests
{
    [Fact]
    public async Task Health_returns_ok()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health");

        response.IsSuccessStatusCode.Should().BeTrue();
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("\"status\":\"ok\"");
    }

    [Fact]
    public async Task Unknown_route_returns_404_not_500()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/v1/does-not-exist");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Swagger_document_is_served_in_development()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/swagger/v1/swagger.json");

        response.IsSuccessStatusCode.Should().BeTrue();
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("Financial Workspace API");
    }

    [Fact]
    public async Task Protected_endpoints_answer_401_with_the_error_envelope()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/v1/users");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("UNAUTHORIZED");
    }
}
