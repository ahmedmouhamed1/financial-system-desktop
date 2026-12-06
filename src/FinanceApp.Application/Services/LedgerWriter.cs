using FinanceApp.Application.Abstractions;
using FinanceApp.Domain.Entities;
using FinanceApp.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace FinanceApp.Application.Services;

/// <summary>
/// BR-5: the ledger is the single source of truth for a client balance, and every entry stores the
/// running balance right after it. Writes must happen inside the caller's transaction.
///
/// A request can write several entries for the same client before saving (a sale writes its debit and the
/// credit for the amount paid together), so the running balance and the sequence must include the entries
/// that are already tracked but not yet persisted - otherwise the second entry would restart from the
/// database state.
/// </summary>
internal static class LedgerWriter
{
    public static async Task<ClientLedgerEntry> AddAsync(
        IAppDbContext db,
        IDateTimeProvider clock,
        ICurrentUser currentUser,
        Guid clientId,
        LedgerType type,
        string referenceType,
        Guid? referenceId,
        string? referenceNumber,
        string? description,
        decimal debit,
        decimal credit,
        CancellationToken cancellationToken)
    {
        var pending = db.LedgerEntries
            .Local
            .Where(e => e.ClientId == clientId)
            .ToList();

        var persistedBalance = await db.LedgerEntries
            .Where(e => e.ClientId == clientId)
            .SumAsync(e => (decimal?)(e.Debit - e.Credit), cancellationToken) ?? 0m;

        var persistedSequence = await db.LedgerEntries
            .Where(e => e.ClientId == clientId)
            .MaxAsync(e => (int?)e.Sequence, cancellationToken) ?? 0;

        var previous = persistedBalance + pending.Sum(e => e.Debit - e.Credit);
        var lastSequence = Math.Max(persistedSequence, pending.Count == 0 ? 0 : pending.Max(e => e.Sequence));

        var entry = new ClientLedgerEntry
        {
            WorkspaceId = currentUser.WorkspaceId ?? Guid.Empty,
            ClientId = clientId,
            Sequence = lastSequence + 1,
            DateUtc = clock.UtcNow,
            Type = type,
            ReferenceType = referenceType,
            ReferenceId = referenceId,
            ReferenceNumber = referenceNumber,
            Description = description,
            Debit = debit,
            Credit = credit,
            BalanceAfter = previous + debit - credit,
        };

        db.LedgerEntries.Add(entry);
        return entry;
    }
}
