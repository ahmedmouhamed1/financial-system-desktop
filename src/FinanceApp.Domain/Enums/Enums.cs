namespace FinanceApp.Domain.Enums;

/// <summary>Section 3. The Host is the workspace creator and additionally may transfer or delete the workspace.</summary>
public enum Role
{
    Host = 0,
    Admin = 1,
    Staff = 2,

    /// <summary>Till operator: sells, looks up and adds customers. Never sees cost prices, stock-in, reports or settings.</summary>
    Cashier = 3,
}

/// <summary>FR-AUTH-3/-4: accounts start Pending and only become Active after approval.</summary>
public enum UserStatus
{
    Pending = 0,
    Active = 1,
    Rejected = 2,
    Disabled = 3,
}

/// <summary>BR-3: posted documents are immutable; Void marks them cancelled instead of deleting.</summary>
public enum DocumentStatus
{
    Posted = 0,
    Voided = 1,
}

/// <summary>Direction of a stock movement (BR-1: quantity = sum(In) - sum(Out) +/- adjustments).</summary>
public enum MovementDirection
{
    In = 0,
    Out = 1,
}

/// <summary>Origin document of a <see cref="Entities.StockMovement"/> row.</summary>
public enum StockDocumentType
{
    StockIn = 0,
    Sale = 1,
    Void = 2,
    Adjustment = 3,
}

/// <summary>BR-5 / FR-CLI-3: the ledger is the single source of truth for a client's balance.</summary>
public enum LedgerType
{
    Sale = 0,
    Payment = 1,
    Adjustment = 2,
    Void = 3,
}

/// <summary>BR-8: computed on read, never stored.</summary>
public enum InstallmentStatus
{
    Upcoming = 0,
    DueToday = 1,
    Overdue = 2,
    Paid = 3,
    Partial = 4,
}

/// <summary>FR-OUT-1</summary>
public enum PaymentMethod
{
    Cash = 0,
    Transfer = 1,
    Other = 2,
}
