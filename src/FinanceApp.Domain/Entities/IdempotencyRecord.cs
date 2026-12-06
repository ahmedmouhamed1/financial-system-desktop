using FinanceApp.Domain.Common;

namespace FinanceApp.Domain.Entities;

/// <summary>
/// Section 11: an idempotency key makes POST /sales and POST /payments safe to retry, so a double click or
/// a network retry can never post the same document twice.
/// </summary>
public sealed class IdempotencyRecord : WorkspaceEntity
{
    /// <summary>Value of the Idempotency-Key request header.</summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>Endpoint identifier, for example "sales" or "payments".</summary>
    public string Endpoint { get; set; } = string.Empty;

    /// <summary>The document that was created for this key; replays return it instead of posting again.</summary>
    public Guid ResourceId { get; set; }
}
