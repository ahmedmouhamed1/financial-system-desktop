using FinanceApp.Domain.Entities;
using FinanceApp.Domain.Enums;
using FinanceApp.Domain.Services;
using FluentAssertions;

namespace FinanceApp.UnitTests.Domain;

/// <summary>BR-7 and acceptance criterion 3: a payment covers the oldest unpaid instalment first.</summary>
public sealed class InstallmentAllocatorTests
{
    private static PaymentScheduleItem Installment(int number, DateOnly due, decimal amount, decimal paid = 0m) => new()
    {
        Id = Guid.NewGuid(),
        ClientId = Guid.NewGuid(),
        SaleDocumentId = Guid.NewGuid(),
        InstallmentNo = number,
        DueDate = due,
        Amount = amount,
        PaidAmount = paid,
    };

    [Fact]
    public void Payment_of_400_makes_january_paid_and_february_partial()
    {
        var january = Installment(1, new DateOnly(2026, 1, 10), 300m);
        var february = Installment(2, new DateOnly(2026, 2, 10), 300m);

        var outcome = InstallmentAllocator.Allocate([february, january], 400m);

        january.PaidAmount.Should().Be(300m);
        january.Status(new DateOnly(2026, 1, 20)).Should().Be(InstallmentStatus.Paid);
        february.PaidAmount.Should().Be(100m);
        february.Status(new DateOnly(2026, 1, 20)).Should().Be(InstallmentStatus.Partial);
        outcome.Allocated.Should().Be(400m);
        outcome.Leftover.Should().Be(0m);
        outcome.Applied.Should().HaveCount(2);
    }

    [Fact]
    public void Amount_beyond_every_installment_becomes_leftover_credit()
    {
        var only = Installment(1, new DateOnly(2026, 1, 10), 300m);

        var outcome = InstallmentAllocator.Allocate([only], 500m);

        outcome.Allocated.Should().Be(300m);
        outcome.Leftover.Should().Be(200m);
        only.PaidAmount.Should().Be(300m);
    }

    [Fact]
    public void Allocation_follows_due_date_not_insertion_order()
    {
        var later = Installment(1, new DateOnly(2026, 6, 1), 100m);
        var earlier = Installment(2, new DateOnly(2026, 5, 1), 100m);

        InstallmentAllocator.Allocate([later, earlier], 100m);

        earlier.PaidAmount.Should().Be(100m);
        later.PaidAmount.Should().Be(0m);
    }

    [Fact]
    public void Already_paid_installments_are_skipped()
    {
        var settled = Installment(1, new DateOnly(2026, 1, 1), 100m, paid: 100m);
        var next = Installment(2, new DateOnly(2026, 2, 1), 100m);

        var outcome = InstallmentAllocator.Allocate([settled, next], 50m);

        outcome.Allocated.Should().Be(50m);
        next.PaidAmount.Should().Be(50m);
        outcome.Applied.Should().ContainSingle();
    }

    [Fact]
    public void No_installments_leaves_the_whole_payment_as_credit()
    {
        var outcome = InstallmentAllocator.Allocate([], 75.5m);

        outcome.Allocated.Should().Be(0m);
        outcome.Leftover.Should().Be(75.5m);
    }
}
