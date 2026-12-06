using FinanceApp.Application.Abstractions;
using FinanceApp.Application.Services;
using FinanceApp.Infrastructure.Localization;
using FinanceApp.Infrastructure.Persistence;
using FinanceApp.Infrastructure.Security;
using FinanceApp.Infrastructure.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace FinanceApp.Infrastructure;

/// <summary>Wires the persistence, security, localization and time services (Sec. 2.3).</summary>
public static class DependencyInjection
{
    /// <summary>Provider switch from assumption A6: SQLite for single-PC, SQL Server for LAN, InMemory for tests.</summary>
    public const string SqlServerProvider = "SqlServer";
    public const string SqliteProvider = "Sqlite";
    public const string InMemoryProvider = "InMemory";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<JwtOptions>().Bind(configuration.GetSection(JwtOptions.SectionName)).ValidateOnStart();
        services.PostConfigure<JwtOptions>(options =>
        {
            if (LocalSigningKeyStore.IsPlaceholder(options.SigningKey))
            {
                options.SigningKey = LocalSigningKeyStore.GetOrCreate(ResolveDataDirectory(configuration));
            }
        });
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IDateTimeProvider, SystemDateTimeProvider>();
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddSingleton<ITokenService, JwtTokenService>();
        services.AddSingleton<IMessageLocalizer, MessageCatalog>();

        services.AddScoped<CurrentUser>();
        services.AddScoped<ICurrentUser>(sp => sp.GetRequiredService<CurrentUser>());

        var provider = configuration["Database:Provider"] ?? InMemoryProvider;

        services.AddDbContext<AppDbContext>((sp, options) =>
        {
            if (string.Equals(provider, SqlServerProvider, StringComparison.OrdinalIgnoreCase))
            {
                var connectionString = configuration.GetConnectionString("SqlServer")
                                       ?? throw new InvalidOperationException(
                                           "ConnectionStrings:SqlServer must be configured when Database:Provider is SqlServer.");
                options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure(3));
            }
            else if (string.Equals(provider, SqliteProvider, StringComparison.OrdinalIgnoreCase))
            {
                // Keep the user's data outside the install folder, which may be read-only under
                // Program Files. An explicit absolute path in configuration still takes precedence.
                var builder = SqliteConnectionBuilder(configuration);

                // Make sure the selected data folder exists before EF opens the file.
                var directory = Path.GetDirectoryName(builder.DataSource);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                options.UseSqlite(builder.ToString());
            }
            else
            {
                // The name is configurable so integration tests can isolate themselves from each other.
                var databaseName = configuration["Database:InMemoryName"] ?? "FinanceApp";
                options.UseInMemoryDatabase(databaseName);
                // Transactions are a no-op in memory; the use cases still call them so the code path is identical.
                options.ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning));
            }
        });

        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<Application.Services.AuthService>();
        services.AddScoped<Application.Services.UserAdminService>();
        services.AddScoped<Application.Services.StockItemService>();
        services.AddScoped<Application.Services.StockInService>();
        services.AddScoped<Application.Services.ClientService>();
        services.AddScoped<Application.Services.ClientAccountService>();
        services.AddScoped<Application.Services.SalesService>();
        services.AddScoped<Application.Services.ReportsService>();
        services.AddScoped<Application.Services.TillActivityService>();
        services.AddScoped<Application.Services.ShiftService>();

        return services;
    }

    /// <summary>
    /// The folder that holds the database, the signing key and other per-install state: the folder of the
    /// SQLite file when one is configured (the installer points it at %ProgramData%), otherwise the
    /// current user's Local AppData.
    /// </summary>
    public static string ResolveDataDirectory(IConfiguration configuration)
    {
        var provider = configuration["Database:Provider"] ?? InMemoryProvider;
        if (string.Equals(provider, SqliteProvider, StringComparison.OrdinalIgnoreCase))
        {
            var directory = Path.GetDirectoryName(SqliteConnectionBuilder(configuration).DataSource);
            if (!string.IsNullOrEmpty(directory))
            {
                return directory;
            }
        }

        return DefaultDataDirectory();
    }

    private static string DefaultDataDirectory() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FinancialWorkspace");

    private static Microsoft.Data.Sqlite.SqliteConnectionStringBuilder SqliteConnectionBuilder(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Sqlite") ?? "Data Source=financeapp.db";
        var builder = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(connectionString);
        if (!Path.IsPathRooted(builder.DataSource))
        {
            builder.DataSource = Path.Combine(DefaultDataDirectory(), builder.DataSource);
        }

        return builder;
    }
}
