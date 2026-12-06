using FinanceApp.Api.Json;
using FinanceApp.Api.Logging;
using FinanceApp.Api.Middleware;
using FinanceApp.Application.Abstractions;
using FinanceApp.Infrastructure;
using FinanceApp.Infrastructure.Persistence;
using FinanceApp.Infrastructure.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;

// When Windows runs the published executable as a service, the working directory is System32, so the
// content root (appsettings.json, logs) must be pinned to the executable folder. Development runs from the
// project folder, where appsettings.json already sits next to the working directory, so nothing changes.
if (!File.Exists(Path.Combine(Directory.GetCurrentDirectory(), "appsettings.json")))
{
    var exeDirectory = AppContext.BaseDirectory;
    if (File.Exists(Path.Combine(exeDirectory, "appsettings.json")))
    {
        Directory.SetCurrentDirectory(exeDirectory);
    }
}

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------- logging
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddDebug();
// Logs live beside the database (installed: %ProgramData%\FinancialWorkspace\logs) so support finds
// everything in one folder.
var logDirectory = Path.Combine(DependencyInjection.ResolveDataDirectory(builder.Configuration), "logs");
builder.Logging.AddProvider(new FileLoggerProvider(logDirectory));

// ---------------------------------------------------------------- services
builder.Services.AddHttpContextAccessor();
builder.Services.AddHostedService<FinanceApp.Api.Hosting.ParentProcessWatcher>();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
        options.JsonSerializerOptions.Converters.Add(new DecimalAsStringJsonConverter());
        options.JsonSerializerOptions.Converters.Add(new NullableDecimalAsStringJsonConverter());
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer();

// Validation parameters are resolved through the same JwtOptions the token service uses, so the key can
// never diverge from the one that signed the token (configuration overrides, key rotation, tests).
builder.Services
    .AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<Microsoft.Extensions.Options.IOptions<JwtOptions>>((options, jwtOptionsAccessor) =>
    {
        var jwt = jwtOptionsAccessor.Value;

        // Keep the short claim names ("sub", "wid", "role") instead of the long WS-Federation ones,
        // because CurrentUser reads them by name.
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = jwt.CreateSigningKey(),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            RoleClaimType = AppClaimTypes.Role,
            NameClaimType = AppClaimTypes.FullName,
        };
    });

builder.Services.AddAuthorization();

// Section 11: rate-limit login so credentials cannot be brute-forced.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("login", httpContext => RateLimitPartition.GetFixedWindowLimiter(
        partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "local",
        factory: _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 20,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
        }));

    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.ContentType = "application/json; charset=utf-8";
        var localizer = context.HttpContext.RequestServices.GetRequiredService<IMessageLocalizer>();
        var language = context.HttpContext.Request.Headers.AcceptLanguage.ToString();
        var payload = JsonSerializer.Serialize(new
        {
            code = "RATE_LIMITED",
            message = localizer.Get("RATE_LIMITED", language),
        });
        await context.HttpContext.Response.WriteAsync(payload, cancellationToken);
    };
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Financial Workspace API",
        Version = "v1",
        Description = "Stock, clients, sales and payments for a financial workspace (Section 8 of the technical documentation).",
    });
});

var app = builder.Build();

// ---------------------------------------------------------------- database bootstrap
await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    // SQL Server keeps the code-first migrations. SQLite databases (single-PC installs) are created from
    // the model so the SQL Server specific migration operations (rowversion, nvarchar) never run on it.
    if (db.Database.ProviderName?.Contains("SqlServer", StringComparison.Ordinal) == true)
    {
        await db.Database.MigrateAsync();
    }
    else
    {
        await db.Database.EnsureCreatedAsync();
        await SqliteSchemaUpgrader.UpgradeAsync(db);
    }
}

// ---------------------------------------------------------------- pipeline
app.UseMiddleware<ExceptionHandlingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/swagger/v1/swagger.json", "Financial Workspace API v1"));
}
else if (app.Configuration.GetValue<bool>("Https:Redirect"))
{
    // Only redirect when an HTTPS endpoint and certificate actually exist (Section 11); the single-PC
    // install binds loopback HTTP on 5080 by default.
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseMiddleware<UnauthorizedResponseMiddleware>();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

// Phase 1 acceptance: the desktop app checks this before showing the login screen (Section 17, step 5).
app.MapGet("/health", () => Results.Ok(new
{
    status = "ok",
    service = "FinanceApp.Api",
    version = typeof(Program).Assembly.GetName().Version?.ToString() ?? "1.0.0",
    utc = DateTime.UtcNow,
})).AllowAnonymous();

app.Run();

/// <summary>Exposed so WebApplicationFactory-based integration tests can reference the entry point.</summary>
public partial class Program;
