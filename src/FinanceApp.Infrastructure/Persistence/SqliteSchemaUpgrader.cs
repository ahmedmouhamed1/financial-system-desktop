using Microsoft.EntityFrameworkCore;

namespace FinanceApp.Infrastructure.Persistence;

/// <summary>
/// Brings an existing single-PC SQLite database up to the current model.
///
/// SQLite databases are created with <c>EnsureCreated</c> (the code-first migrations contain SQL Server
/// types, see DECISIONS D24). <c>EnsureCreated</c> does nothing on a database that already exists, so
/// columns added after the first release would be missing on customer machines. Each step below is
/// idempotent: it checks the live schema first and only adds what is missing, so it is safe on a brand-new
/// database (already complete) and on any older one. Add a step here for every new column or index.
/// </summary>
public static class SqliteSchemaUpgrader
{
    private sealed record Step(string Table, string Column, string AddColumnSql);

    private static readonly Step[] Columns =
    [
        // 2026-11: barcode support and the cashier's walk-in customer.
        new("StockItems", "Barcode", "ALTER TABLE \"StockItems\" ADD COLUMN \"Barcode\" TEXT NULL"),
        new("Clients", "IsWalkIn", "ALTER TABLE \"Clients\" ADD COLUMN \"IsWalkIn\" INTEGER NOT NULL DEFAULT 0"),

        // 2026-11 (1.5): payment serial numbers for the saved PDF receipts.
        new("Payments", "Number", "ALTER TABLE \"Payments\" ADD COLUMN \"Number\" TEXT NULL"),
    ];

    /// <summary>Tables added after the first release (1.6: cashier shifts).</summary>
    private static readonly string[] NewTables = ["Shifts"];

    private static readonly string[] Indexes =
    [
        "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_StockItems_WorkspaceId_Barcode\" ON \"StockItems\" (\"WorkspaceId\", \"Barcode\")",
        "CREATE INDEX IF NOT EXISTS \"IX_Payments_WorkspaceId_Number\" ON \"Payments\" (\"WorkspaceId\", \"Number\")",
    ];

    public static async Task UpgradeAsync(AppDbContext db, CancellationToken cancellationToken = default)
    {
        if (db.Database.ProviderName?.Contains("Sqlite", StringComparison.Ordinal) != true)
        {
            return;
        }

        var connection = db.Database.GetDbConnection();
        var closeAfter = connection.State != System.Data.ConnectionState.Open;
        if (closeAfter)
        {
            await connection.OpenAsync(cancellationToken);
        }

        try
        {
            // New tables: take the exact CREATE statements EF would use for a fresh database.
            foreach (var table in NewTables)
            {
                if (!await TableExistsAsync(connection, table, cancellationToken))
                {
                    foreach (var sql in CreateStatementsFor(db, table))
                    {
                        await ExecuteAsync(connection, sql, cancellationToken);
                    }
                }
            }

            foreach (var step in Columns)
            {
                if (!await ColumnExistsAsync(connection, step.Table, step.Column, cancellationToken))
                {
                    await ExecuteAsync(connection, step.AddColumnSql, cancellationToken);
                }
            }

            foreach (var sql in Indexes)
            {
                await ExecuteAsync(connection, sql, cancellationToken);
            }
        }
        finally
        {
            if (closeAfter)
            {
                await connection.CloseAsync();
            }
        }
    }

    private static async Task<bool> TableExistsAsync(
        System.Data.Common.DbConnection connection,
        string table,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = $table";
        var parameter = command.CreateParameter();
        parameter.ParameterName = "$table";
        parameter.Value = table;
        command.Parameters.Add(parameter);
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt64(result, System.Globalization.CultureInfo.InvariantCulture) > 0;
    }

    /// <summary>The CREATE TABLE and CREATE INDEX statements of one table from EF's own create script.</summary>
    private static IEnumerable<string> CreateStatementsFor(AppDbContext db, string table)
    {
        var script = db.Database.GenerateCreateScript();
        foreach (var statement in script.Split(";", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (statement.StartsWith($"CREATE TABLE \"{table}\"", StringComparison.Ordinal)
                || (statement.Contains("INDEX", StringComparison.Ordinal) && statement.Contains($" ON \"{table}\"", StringComparison.Ordinal)))
            {
                yield return statement;
            }
        }
    }

    private static async Task<bool> ColumnExistsAsync(
        System.Data.Common.DbConnection connection,
        string table,
        string column,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT COUNT(*) FROM pragma_table_info('{table}') WHERE name = $column";
        var parameter = command.CreateParameter();
        parameter.ParameterName = "$column";
        parameter.Value = column;
        command.Parameters.Add(parameter);
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt64(result, System.Globalization.CultureInfo.InvariantCulture) > 0;
    }

    private static async Task ExecuteAsync(
        System.Data.Common.DbConnection connection,
        string sql,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
