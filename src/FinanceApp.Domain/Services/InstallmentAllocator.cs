using FinanceApp.Domain.Entities;

namespace FinanceApp.Domain.Services;

/// <summary>Result of applying one payment to a client's unpaid installments.</summary>
public sealed record AllocationOutcome(
    IReadOnlyList<(Guid ScheduleItemId, decimal Amount)> Applied,
    decimal Leftover)
{
    public decimal Allocated => Applied.Sum(a => a.Amount);
}

/// <summary>
/// BR-7 / Section 14.5: apply a payment to unpaid installments ordered by due date ascending.
/// Amounts beyond the last installment are returned as leftover and become client credit (BR-5).
/// </summary>
public static class InstallmentAllocator
{
    public static AllocationOutcome Allocate(IEnumerable<PaymentScheduleItem> installments, decimal payment)
    {
        ArgumentNullException.ThrowIfNull(installments);

        var applied = new List<(Guid, decimal)>();
        var left = payment;

        foreach (var item in installments
                     .Where(i => i.Outstanding > 0)
                     .OrderBy(i => i.DueDate)
                     .ThenBy(i => i.InstallmentNo))
        {
            if (left <= 0)
            {
                break;
            }

            var amount = item.ApplyPayment(left);
            if (amount > 0)
            {
                applied.Add((item.Id, amount));
                left -= amount;
            }
        }

        return new AllocationOutcome(applied, decimal.Round(left, 2, MidpointRounding.AwayFromZero));
    }
}
