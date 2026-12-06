using FinanceApp.Domain.Services;
using FluentAssertions;

namespace FinanceApp.UnitTests.Domain;

/// <summary>BR-6 and acceptance criterion 2: instalment rounding must sum back to the exact remaining amount.</summary>
public sealed class ScheduleBuilderTests
{
    [Fact]
    public void Splits_1000_into_3_installments_with_last_absorbing_the_rounding()
    {
        var firstDue = new DateOnly(2026, 1, 15);

        var result = ScheduleBuilder.Build(1000m, 3, firstDue, ScheduleBuilder.Interval("monthly"));

        result.Select(i => i.Amount).Should().Equal(333.33m, 333.33m, 333.34m);
        result.Sum(i => i.Amount).Should().Be(1000.00m);
        result.Select(i => i.DueDate).Should().Equal(
            new DateOnly(2026, 1, 15),
            new DateOnly(2026, 2, 15),
            new DateOnly(2026, 3, 15));
        result.Select(i => i.InstallmentNo).Should().Equal(1, 2, 3);
    }

    [Theory]
    [InlineData(1000, 3)]
    [InlineData(100, 7)]
    [InlineData(0.05, 3)]
    [InlineData(999999.99, 12)]
    [InlineData(1, 1)]
    [InlineData(50, 9)]
    public void Installments_always_sum_to_the_exact_remaining_amount(decimal remaining, int count)
    {
        var result = ScheduleBuilder.Build(remaining, count, new DateOnly(2026, 3, 1), d => d.AddDays(30));

        result.Sum(i => i.Amount).Should().Be(remaining);
        result.Should().HaveCount(count);
        result.Should().OnlyContain(i => i.Amount >= 0);
    }

    [Fact]
    public void Weekly_interval_advances_seven_days()
    {
        var result = ScheduleBuilder.Build(300m, 3, new DateOnly(2026, 5, 1), ScheduleBuilder.Interval("weekly"));

        result[1].DueDate.Should().Be(new DateOnly(2026, 5, 8));
        result[2].DueDate.Should().Be(new DateOnly(2026, 5, 15));
    }

    [Fact]
    public void Monthly_interval_clamps_to_the_end_of_a_short_month()
    {
        var result = ScheduleBuilder.Build(200m, 2, new DateOnly(2026, 1, 31), ScheduleBuilder.Interval("monthly"));

        result[1].DueDate.Should().Be(new DateOnly(2026, 2, 28));
    }

    [Fact]
    public void A_single_installment_takes_the_whole_amount()
    {
        var result = ScheduleBuilder.Build(1234.56m, 1, new DateOnly(2026, 1, 1), d => d.AddDays(1));

        result.Should().ContainSingle();
        result[0].Amount.Should().Be(1234.56m);
    }

    [Fact]
    public void Rejects_zero_or_negative_inputs()
    {
        var act1 = () => ScheduleBuilder.Build(0m, 3, new DateOnly(2026, 1, 1), d => d);
        var act2 = () => ScheduleBuilder.Build(10m, 0, new DateOnly(2026, 1, 1), d => d);

        act1.Should().Throw<ArgumentOutOfRangeException>();
        act2.Should().Throw<ArgumentOutOfRangeException>();
    }
}
