using System.Diagnostics;

namespace FinanceApp.Api.Hosting;

/// <summary>
/// The desktop client starts this API with <c>--parent-pid &lt;pid&gt;</c>. When that process exits (normal
/// close, crash or kill), the API shuts itself down, so no orphaned service keeps the database file and the
/// port after the app is gone. Without the argument (developer runs, LAN service) nothing happens.
/// </summary>
public sealed class ParentProcessWatcher : BackgroundService
{
    private readonly IConfiguration _configuration;
    private readonly IHostApplicationLifetime _lifetime;
    private readonly ILogger<ParentProcessWatcher> _logger;

    public ParentProcessWatcher(
        IConfiguration configuration,
        IHostApplicationLifetime lifetime,
        ILogger<ParentProcessWatcher> logger)
    {
        _configuration = configuration;
        _lifetime = lifetime;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!int.TryParse(_configuration["parent-pid"], out var parentId) || parentId <= 0)
        {
            return;
        }

        Process parent;
        try
        {
            parent = Process.GetProcessById(parentId);
        }
        catch (ArgumentException)
        {
            _logger.LogWarning("Parent process {ParentId} is not running; stopping the API.", parentId);
            _lifetime.StopApplication();
            return;
        }

        using (parent)
        {
            try
            {
                await parent.WaitForExitAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }

        _logger.LogInformation("Desktop client {ParentId} exited; stopping the API.", parentId);
        _lifetime.StopApplication();
    }
}
