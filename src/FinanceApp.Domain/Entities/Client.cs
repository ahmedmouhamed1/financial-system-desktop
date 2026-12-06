using FinanceApp.Domain.Common;
using FinanceApp.Domain.Enums;

namespace FinanceApp.Domain.Entities;

/// <summary>FR-CLI-1: a client always has a name and a phone number; the phone is unique per workspace.</summary>
public sealed class Client : WorkspaceEntity
{
    public string Name { get; set; } = string.Empty;

    /// <summary>BR-9: stored normalized (spaces, dashes and parentheses removed) and unique per workspace.</summary>
    public string Phone { get; set; } = string.Empty;

    public string? Phone2 { get; set; }

    public string? Address { get; set; }

    public string? Notes { get; set; }

    public bool IsArchived { get; set; }

    /// <summary>
    /// The built-in "cash customer" used by the cashier screen for anonymous, fully paid sales. One per
    /// workspace, created on demand, hidden from the client list.
    /// </summary>
    public bool IsWalkIn { get; set; }

    /// <summary>Placeholder phone of the walk-in client; it cannot collide with a normalized real number.</summary>
    public const string WalkInPhone = "WALK-IN";

    public List<ClientLedgerEntry> LedgerEntries { get; set; } = [];

    public List<PaymentScheduleItem> ScheduleItems { get; set; } = [];

    public List<Payment> Payments { get; set; } = [];

    /// <summary>
    /// Egyptian mobile numbers: 11 digits starting with 01 (010, 011, 012, 015). International forms
    /// (+20 1x..., 0020 1x...) are converted to the local 01x form. Returns null when the number is not valid.
    /// </summary>
    public static string? NormalizeMobile(string? raw)
    {
        var digits = new string((raw ?? string.Empty).Where(char.IsDigit).ToArray());
        if (digits.StartsWith("0020", StringComparison.Ordinal))
        {
            digits = "0" + digits[4..];
        }
        else if (digits.StartsWith("20", StringComparison.Ordinal) && digits.Length == 12)
        {
            digits = "0" + digits[2..];
        }

        return digits.Length == 11 && digits.StartsWith("01", StringComparison.Ordinal) ? digits : null;
    }

    /// <summary>BR-9: keep digits only, and a single leading '+'.</summary>
    public static string NormalizePhone(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        var trimmed = raw.Trim();
        var hasPlus = trimmed.StartsWith('+');
        var digits = new string(trimmed.Where(char.IsDigit).ToArray());
        return hasPlus ? "+" + digits : digits;
    }
}

/// <summary>FR-CLI-3 tab 2. Append-only account log; BR-5 defines the balance as sum(debit) - sum(credit).</summary>
public sealed class ClientLedgerEntry : WorkspaceEntity
{
    public Guid ClientId { get; set; }

    /// <summary>
    /// Monotonic position inside the client's ledger. Two entries can share a timestamp (a sale writes its
    /// debit and its paid credit together), so the running balance needs a stable order.
    /// </summary>
    public int Sequence { get; set; }

    public DateTime DateUtc { get; set; } = DateTime.UtcNow;

    public LedgerType Type { get; set; }

    /// <summary>Name of the source document type, for example "SaleDocument".</summary>
    public string ReferenceType { get; set; } = string.Empty;

    public Guid? ReferenceId { get; set; }

    public string? ReferenceNumber { get; set; }

    public string? Description { get; set; }

    public decimal Debit { get; set; }

    public decimal Credit { get; set; }

    /// <summary>Running balance right after this entry, in document order.</summary>
    public decimal BalanceAfter { get; set; }
}

/// <summary>FR-CLI-3 tab 3 / BR-6..BR-8: one installment of a sale's payment plan.</summary>
public sealed class PaymentScheduleItem : WorkspaceEntity
{
    public Guid ClientId { get; set; }

    public Guid SaleDocumentId { get; set; }

    public int InstallmentNo { get; set; }

    public DateOnly DueDate { get; set; }

    public decimal Amount { get; set; }

    public decimal PaidAmount { get; set; }

    public decimal Outstanding => Amount - PaidAmount;

    /// <summary>BR-7: apply an amount to this installment, capped at what is still owed.</summary>
    public decimal ApplyPayment(decimal amount)
    {
        if (amount <= 0)
        {
            return 0m;
        }

        var applied = Math.Min(amount, Outstanding);
        PaidAmount += applied;
        return applied;
    }

    /// <summary>
    /// BR-8: computed on read, never stored. Fully paid wins; then past-due, due-today, partially paid, upcoming.
    /// </summary>
    public InstallmentStatus Status(DateOnly today)
    {
        if (PaidAmount >= Amount)
        {
            return InstallmentStatus.Paid;
        }

        if (DueDate < today)
        {
            return InstallmentStatus.Overdue;
        }

        if (DueDate == today)
        {
            return InstallmentStatus.DueToday;
        }

        return PaidAmount > 0 ? InstallmentStatus.Partial : InstallmentStatus.Upcoming;
    }
}

/// <summary>FR-CLI-4: a client payment, allocated to the oldest unpaid installments first (BR-7).</summary>
public sealed class Payment : WorkspaceEntity
{
    public Guid ClientId { get; set; }

    /// <summary>Serial number printed on the receipt and used as the PDF file name (PY-000001). Null for payments made before 1.5.</summary>
    public string? Number { get; set; }

    public DateTime DateUtc { get; set; } = DateTime.UtcNow;

    public decimal Amount { get; set; }

    public PaymentMethod Method { get; set; } = PaymentMethod.Cash;

    public string? Note { get; set; }

    public DocumentStatus Status { get; set; } = DocumentStatus.Posted;

    public List<PaymentAllocation> Allocations { get; set; } = [];
}

/// <summary>BR-7: how much of a payment landed on one installment.</summary>
public sealed class PaymentAllocation : WorkspaceEntity
{
    public Guid PaymentId { get; set; }

    public Guid ScheduleItemId { get; set; }

    public decimal Amount { get; set; }
}

/// <summary>FR-AUD: who did what, when. Admins can filter by date, user and type.</summary>
public sealed class AuditLog : WorkspaceEntity
{
    public Guid? UserId { get; set; }

    public string Action { get; set; } = string.Empty;

    public string EntityType { get; set; } = string.Empty;

    public Guid? EntityId { get; set; }

    public string? DetailsJson { get; set; }
}
