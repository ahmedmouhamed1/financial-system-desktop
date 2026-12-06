using FinanceApp.Domain.Common;
using FinanceApp.Domain.Entities;
using FinanceApp.Domain.Enums;
using FluentAssertions;

namespace FinanceApp.UnitTests.Domain;

/// <summary>BR-1, BR-4, BR-9 and the account rules from Section 4.</summary>
public sealed class DomainRuleTests
{
    [Fact]
    public void Selling_more_than_available_throws_STOCK_INSUFFICIENT()
    {
        var item = new StockItem { Code = "A100", NameEn = "Engine oil", QuantityOnHand = 3m };

        var act = () => item.Decrease(5m);

        act.Should().Throw<DomainRuleException>()
            .Which.Code.Should().Be(ErrorCodes.StockInsufficient);
        item.QuantityOnHand.Should().Be(3m);
    }

    [Fact]
    public void Stock_in_increases_the_cached_quantity()
    {
        var item = new StockItem { Code = "A100", NameEn = "Engine oil", QuantityOnHand = 3m };

        item.Increase(7.5m);

        item.QuantityOnHand.Should().Be(10.5m);
    }

    [Fact]
    public void Low_stock_uses_the_threshold()
    {
        var item = new StockItem { LowStockThreshold = 5m, QuantityOnHand = 5m };

        item.IsLowStock.Should().BeTrue();

        item.Increase(1m);
        item.IsLowStock.Should().BeFalse();
    }

    [Fact]
    public void Discount_above_subtotal_is_rejected()
    {
        var sale = new SaleDocument { Discount = 100m };
        sale.Lines.Add(new SaleLine { Quantity = 1m, UnitPrice = 50m });

        var act = sale.Recalculate;

        act.Should().Throw<DomainRuleException>().Which.Code.Should().Be(ErrorCodes.DiscountExceedsSubtotal);
    }

    [Fact]
    public void Sale_totals_follow_BR4()
    {
        var sale = new SaleDocument { Discount = 25.5m, PaidNow = 300m };
        sale.Lines.Add(new SaleLine { Quantity = 2m, UnitPrice = 200m });
        sale.Lines.Add(new SaleLine { Quantity = 1m, UnitPrice = 50m });

        sale.Recalculate();

        sale.Subtotal.Should().Be(450m);
        sale.Total.Should().Be(424.50m);
        sale.Remaining.Should().Be(124.50m);
    }

    [Theory]
    [InlineData("010 1234-5678", "01012345678")]
    [InlineData(" +20 (100) 555.123", "+20100555123")]
    [InlineData("  ", "")]
    public void Phone_numbers_are_normalized(string raw, string expected)
    {
        Client.NormalizePhone(raw).Should().Be(expected);
    }

    [Fact]
    public void Five_failed_logins_lock_the_account_for_ten_minutes()
    {
        var user = new User();
        var now = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

        for (var i = 0; i < 5; i++)
        {
            user.RegisterFailedLogin(now);
        }

        user.IsLockedOut(now).Should().BeTrue();
        user.IsLockedOut(now.AddMinutes(9)).Should().BeTrue();
        user.IsLockedOut(now.AddMinutes(11)).Should().BeFalse();
    }

    [Fact]
    public void The_host_can_never_be_disabled()
    {
        var host = new User { Role = Role.Host, Status = UserStatus.Active };

        var act = host.Disable;

        act.Should().Throw<DomainRuleException>().Which.Code.Should().Be(ErrorCodes.HostCannotBeDisabled);
        host.Status.Should().Be(UserStatus.Active);
    }

    [Fact]
    public void Approval_activates_a_pending_user_with_the_chosen_role()
    {
        var user = new User { Status = UserStatus.Pending };
        var approver = Guid.NewGuid();

        user.Approve(Role.Staff, approver, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));

        user.Status.Should().Be(UserStatus.Active);
        user.Role.Should().Be(Role.Staff);
        user.ApprovedBy.Should().Be(approver);
    }

    [Fact]
    public void Display_name_follows_the_locale_and_falls_back()
    {
        var item = new StockItem { NameEn = "Engine oil", NameAr = "زيت محرك" };
        var withoutArabic = new StockItem { NameEn = "Bolt", NameAr = null };

        item.DisplayName("ar").Should().Be("زيت محرك");
        item.DisplayName("en").Should().Be("Engine oil");
        withoutArabic.DisplayName("ar").Should().Be("Bolt");
    }
}
