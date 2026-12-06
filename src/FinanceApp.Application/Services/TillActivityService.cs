using FinanceApp.Application.Abstractions;
using FinanceApp.Application.Common;

namespace FinanceApp.Application.Services;

/// <summary>Records till events (hold, resume, clear, cash drawer, reprint) in the audit trail.</summary>
public sealed class TillActivityService
{
    private readonly IAppDbContext _db;
    private readonly IAuditService _audit;

    public TillActivityService(IAppDbContext db, IAuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    public async Task RecordAsync(string action, string? details, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(action) || !AuditActions.TillEvents.Contains(action.Trim()))
        {
            throw new ValidationAppException(new Dictionary<string, string[]> { ["action"] = ["Unknown till action."] });
        }

        var text = string.IsNullOrWhiteSpace(details) ? null : details.Trim();
        if (text is { Length: > 500 })
        {
            text = text[..500];
        }

        _audit.Write(action.Trim(), "Till", null, text is null ? null : new { details = text });
        await _db.SaveChangesAsync(cancellationToken);
    }
}
