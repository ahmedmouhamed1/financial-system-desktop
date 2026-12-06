using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace FinanceApp.IntegrationTests;

/// <summary>
/// Boots the real API in-process with an isolated InMemory database per factory, so tests never see
/// each other's data. The content root is resolved from the repository (the in-process runner starts
/// from another directory, see docs/DECISIONS.md D9).
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string _databaseName = "TestDb_" + Guid.NewGuid().ToString("N");

    public static string ApiContentRoot
    {
        get
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "FinanceApp.sln")))
            {
                directory = directory.Parent;
            }

            if (directory is null)
            {
                throw new InvalidOperationException("Could not locate the repository root (FinanceApp.sln).");
            }

            return Path.Combine(directory.FullName, "src", "FinanceApp.Api");
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseContentRoot(ApiContentRoot);
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Database:Provider"] = "InMemory",
                ["Database:InMemoryName"] = _databaseName,
                ["Jwt:SigningKey"] = "integration-test-signing-key-0123456789abcdef",
            });
        });
    }
}
