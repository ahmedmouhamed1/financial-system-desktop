using FinanceApp.Application.Abstractions;

namespace FinanceApp.Infrastructure.Time;

/// <summary>BR-11: store UTC, display local. The local day drives BR-8 and the dashboard.</summary>
public sealed class SystemDateTimeProvider : IDateTimeProvider
{
    private readonly TimeProvider _timeProvider;
    private readonly TimeZoneInfo _localTimeZone;

    public SystemDateTimeProvider(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
        _localTimeZone = TimeZoneInfo.Local;
    }

    public DateTime UtcNow => _timeProvider.GetUtcNow().UtcDateTime;

    public DateOnly TodayLocal
    {
        get
        {
            var local = TimeZoneInfo.ConvertTimeFromUtc(UtcNow, _localTimeZone);
            return DateOnly.FromDateTime(local);
        }
    }
}
