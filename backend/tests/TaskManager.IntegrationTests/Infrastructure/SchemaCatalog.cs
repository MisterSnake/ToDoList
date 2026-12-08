using Dapper;
using Microsoft.Data.SqlClient;

namespace TaskManager.IntegrationTests.Infrastructure;

public sealed record SchemaColumn(string Name, string Type, int? MaxLength, string Nullable);

public sealed record SchemaIndex(string Name, bool IsPrimaryKey, bool IsUnique, string Columns);

/// <summary>Reads the shape of a table from the SQL Server catalog views.</summary>
public static class SchemaCatalog
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    public static async Task<SchemaColumn[]> ColumnsAsync(this SqlConnection connection, string table)
    {
        var columns = await connection.QueryAsync<(string, string, int?, string)>(new CommandDefinition(
            """
            SELECT COLUMN_NAME, DATA_TYPE, CHARACTER_MAXIMUM_LENGTH, IS_NULLABLE
            FROM INFORMATION_SCHEMA.COLUMNS
            WHERE TABLE_SCHEMA = 'dbo' AND TABLE_NAME = @table
            """,
            new { table },
            cancellationToken: CancellationToken));

        return columns.Select(c => new SchemaColumn(c.Item1, c.Item2, c.Item3, c.Item4)).ToArray();
    }

    /// <summary>The indexes of a table, with their key columns in key order.</summary>
    public static async Task<SchemaIndex[]> IndexesAsync(this SqlConnection connection, string table)
    {
        var indexes = await connection.QueryAsync<(string, bool, bool, string)>(new CommandDefinition(
            """
            SELECT i.name, i.is_primary_key, i.is_unique,
                STRING_AGG(c.name, ', ') WITHIN GROUP (ORDER BY ic.key_ordinal)
            FROM sys.indexes i
            JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
            JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
            WHERE i.object_id = OBJECT_ID(@table) AND ic.is_included_column = 0
            GROUP BY i.name, i.is_primary_key, i.is_unique
            """,
            new { table = $"dbo.{table}" },
            cancellationToken: CancellationToken));

        return indexes.Select(i => new SchemaIndex(i.Item1, i.Item2, i.Item3, i.Item4)).ToArray();
    }
}
