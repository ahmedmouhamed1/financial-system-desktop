using FinanceApp.Application.Abstractions;
using FinanceApp.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FinanceApp.Infrastructure.Persistence;

/// <summary>Context used by "dotnet ef" migrations; the connection string only needs to be valid, not reachable.</summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args) =>
        new(
            new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlServer("Server=(localdb)\\MSSQLLocalDB;Database=FinanceApp;Trusted_Connection=True;TrustServerCertificate=True")
                .Options,
            new NullCurrentUser());
}

/// <summary>Anonymous identity for design-time and migration tooling.</summary>
public sealed class NullCurrentUser : ICurrentUser
{
    public Guid? UserId => null;

    public Guid? WorkspaceId => null;

    public Role Role => Role.Staff;

    public string Language => "en";

    public bool IsAuthenticated => false;

    public bool IsInRole(params Role[] roles) => false;

    public void SetSession(Guid workspaceId, Guid? userId, Role role, string? language = null)
    {
        // Anonymous design-time context: sessions are not meaningful here.
    }
}
