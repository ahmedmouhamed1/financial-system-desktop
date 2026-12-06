using System.Collections.Concurrent;
using System.Text;

namespace FinanceApp.Api.Logging;

/// <summary>
/// Minimal rolling file logger. The document asks for Serilog; this installation cannot restore it
/// (offline package cache has no Serilog), so the same behaviour - one line per event, daily files under
/// "logs" - is provided by a self-contained provider. Section 11: never log passwords or tokens; the
/// middleware never passes request bodies to this logger.
/// </summary>
public sealed class FileLoggerProvider : ILoggerProvider
{
    private readonly string _directory;
    private readonly ConcurrentDictionary<string, FileLogger> _loggers = new();
    private readonly object _writeLock = new();

    public FileLoggerProvider(string directory)
    {
        _directory = directory;
        Directory.CreateDirectory(_directory);
    }

    public ILogger CreateLogger(string categoryName) =>
        _loggers.GetOrAdd(categoryName, name => new FileLogger(name, this));

    public void Dispose()
    {
        _loggers.Clear();
    }

    private void Write(string line)
    {
        try
        {
            var path = Path.Combine(_directory, $"api-{DateTime.Now:yyyy-MM-dd}.log");
            lock (_writeLock)
            {
                File.AppendAllText(path, line + Environment.NewLine, Encoding.UTF8);
            }
        }
        catch (IOException)
        {
            // Logging must never break a request.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private sealed class FileLogger : ILogger
    {
        private readonly string _category;
        private readonly FileLoggerProvider _provider;

        public FileLogger(string category, FileLoggerProvider provider)
        {
            _category = category;
            _provider = provider;
        }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
            {
                return;
            }

            var message = formatter(state, exception);
            var builder = new StringBuilder()
                .Append(DateTime.UtcNow.ToString("O"))
                .Append(' ').Append(logLevel.ToString().ToUpperInvariant())
                .Append(' ').Append(_category)
                .Append(" - ").Append(message);

            if (exception is not null)
            {
                builder.Append(" | ").Append(exception.GetType().Name).Append(": ").Append(exception.Message);
            }

            _provider.Write(builder.ToString());
        }
    }
}
