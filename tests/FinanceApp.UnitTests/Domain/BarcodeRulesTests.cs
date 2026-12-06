using FinanceApp.Domain.Entities;
using FinanceApp.Domain.Services;
using FluentAssertions;

namespace FinanceApp.UnitTests.Domain;

public sealed class BarcodeRulesTests
{
    [Theory]
    [InlineData("5901234123457")] // EAN-13 reference example
    [InlineData("4006381333931")] // EAN-13
    [InlineData("96385074")]      // EAN-8
    [InlineData("036000291452")]  // UPC-A
    public void Valid_gs1_codes_pass(string code) => BarcodeRules.IsValidGs1(code).Should().BeTrue();

    [Theory]
    [InlineData("5901234123458")]
    [InlineData("12345")]
    [InlineData("59012341234AB")]
    [InlineData("")]
    public void Invalid_gs1_codes_fail(string code) => BarcodeRules.IsValidGs1(code).Should().BeFalse();

    [Fact]
    public void In_store_codes_use_prefix_20_and_a_valid_check_digit()
    {
        var code = BarcodeRules.InStoreEan13(1);
        code.Should().Be("2000000000015");
        BarcodeRules.IsValidGs1(code).Should().BeTrue();
        BarcodeRules.InStoreSequence(code).Should().Be(1);
        BarcodeRules.InStoreSequence("5901234123457").Should().BeNull();
    }

    [Fact]
    public void Scanner_control_characters_are_stripped()
    {
        StockItem.NormalizeBarcode(" 5901234123457\r\n").Should().Be("5901234123457");
        StockItem.NormalizeBarcode("   ").Should().BeNull();
    }
}

public sealed class AnchoredScheduleTests
{
    [Fact]
    public void Monthly_dates_are_counted_from_the_first_due_date()
    {
        var result = ScheduleBuilder.Build(300m, 3, new DateOnly(2026, 1, 31), "monthly");
        result.Select(r => r.DueDate).Should().Equal(
            new DateOnly(2026, 1, 31), new DateOnly(2026, 2, 28), new DateOnly(2026, 3, 31));
    }

    [Fact]
    public void Weekly_dates_advance_seven_days()
    {
        var result = ScheduleBuilder.Build(200m, 2, new DateOnly(2026, 5, 1), "weekly");
        result[1].DueDate.Should().Be(new DateOnly(2026, 5, 8));
    }
}
