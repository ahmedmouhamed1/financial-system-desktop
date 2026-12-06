namespace FinanceApp.Domain.Services;

/// <summary>One generated installment (BR-6).</summary>
public readonly record struct ScheduledInstallment(int InstallmentNo, DateOnly DueDate, decimal Amount);

/// <summary>
/// BR-6 / Section 14.5: split <paramref name="remaining"/> into <paramref name="count"/> installments,
/// rounding each to 2 decimals with the last one absorbing the difference so the sum is exact.
/// </summary>
public static class ScheduleBuilder
{
    public static IReadOnlyList<ScheduledInstallment> Build(
        decimal remaining,
        int count,
        DateOnly firstDueDate,
        Func<DateOnly, DateOnly> nextDate)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(remaining);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        ArgumentNullException.ThrowIfNull(nextDate);

        var each = decimal.Round(remaining / count, 2, MidpointRounding.AwayFromZero);
        var result = new List<ScheduledInstallment>(count);
        var due = firstDueDate;

        for (var i = 1; i <= count; i++)
        {
            var amount = i == count ? remaining - each * (count - 1) : each;
            result.Add(new ScheduledInstallment(i, due, amount));
            due = nextDate(due);
        }

        return result;
    }

    /// <summary>
    /// FR-OUT-4 schedule where every due date is counted from the first one, so a plan starting on the
    /// 31st returns to the 31st after a short month (Jan 31, Feb 28, Mar 31) instead of drifting to the 28th.
    /// </summary>
    public static IReadOnlyList<ScheduledInstallment> Build(decimal remaining, int count, DateOnly firstDueDate, string interval)
    {
        var kind = (interval ?? "monthly").Trim().ToLowerInvariant();
        var index = 0;
        return Build(remaining, count, firstDueDate, _ =>
        {
            index++;
            return kind switch
            {
                "weekly" => firstDueDate.AddDays(7 * index),
                "daily" => firstDueDate.AddDays(index),
                _ => AddMonthsClamped(firstDueDate, index),
            };
        });
    }

    /// <summary>Weekly / monthly / custom intervals of FR-OUT-4. A month interval keeps the day of month, clamped to month length.</summary>
    public static Func<DateOnly, DateOnly> Interval(string interval, int step = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(step);

        return interval.Trim().ToLowerInvariant() switch
        {
            "weekly" => date => date.AddDays(7 * step),
            "monthly" => date => AddMonthsClamped(date, step),
            "daily" => date => date.AddDays(step),
            _ => date => AddMonthsClamped(date, step),
        };
    }

    private static DateOnly AddMonthsClamped(DateOnly date, int months)
    {
        var year = date.Year;
        var month = date.Month + months;
        year += (month - 1) / 12;
        month = ((month - 1) % 12) + 1;
        var day = Math.Min(date.Day, DateTime.DaysInMonth(year, month));
        return new DateOnly(year, month, day);
    }
}
