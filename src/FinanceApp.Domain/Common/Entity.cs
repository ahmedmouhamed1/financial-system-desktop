namespace FinanceApp.Domain.Common;

/// <summary>
/// Base type for every persisted record. Section 7: all tables carry Id, CreatedAtUtc and CreatedBy.
/// </summary>
public abstract class Entity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public Guid? CreatedBy { get; set; }
}

/// <summary>
/// Base type for every record that belongs to a workspace. EF Core applies a global query filter on
/// <see cref="WorkspaceId"/> so a request can never observe another workspace's rows (BR, Section 7, FR isolation).
/// </summary>
public abstract class WorkspaceEntity : Entity
{
    public Guid WorkspaceId { get; set; }
}
