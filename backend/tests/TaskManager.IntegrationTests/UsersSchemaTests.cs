using Dapper;
using Microsoft.Data.SqlClient;
using TaskManager.IntegrationTests.Infrastructure;

namespace TaskManager.IntegrationTests;

/// <summary>The schema that the migrations create for accounts.</summary>
public class UsersSchemaTests(SqlServerContainerFixture sqlServer)
{
    [Fact]
    public async Task Users_table_has_the_designed_columns_and_lengths()
    {
        await using var connection = new SqlConnection(sqlServer.ConnectionString);

        var columns = await connection.ColumnsAsync("users");

        columns.ShouldBe(
        [
            new SchemaColumn("id", "uniqueidentifier", null, "NO"),
            new SchemaColumn("email", "nvarchar", 254, "NO"),
            new SchemaColumn("normalized_email", "nvarchar", 254, "NO"),
            new SchemaColumn("display_name", "nvarchar", 100, "NO"),
            new SchemaColumn("password_hash", "nvarchar", 255, "NO"),
            new SchemaColumn("created_at", "datetimeoffset", null, "NO"),
        ], ignoreOrder: true);
    }

    // The default collation treats some different characters as equal, which would let the database, rather than
    // EmailNormalizer, decide which emails are the same account.
    [Fact]
    public async Task Normalized_email_is_compared_byte_by_byte()
    {
        await using var connection = new SqlConnection(sqlServer.ConnectionString);

        var collation = await connection.ExecuteScalarAsync<string>(new CommandDefinition(
            """
            SELECT COLLATION_NAME FROM INFORMATION_SCHEMA.COLUMNS
            WHERE TABLE_SCHEMA = 'dbo' AND TABLE_NAME = 'users' AND COLUMN_NAME = 'normalized_email'
            """,
            cancellationToken: TestContext.Current.CancellationToken));

        collation.ShouldBe("Latin1_General_100_BIN2");
    }

    [Fact]
    public async Task Users_table_has_a_primary_key_on_id_and_a_unique_index_on_the_normalized_email()
    {
        await using var connection = new SqlConnection(sqlServer.ConnectionString);

        var indexes = await connection.IndexesAsync("users");

        indexes.ShouldBe(
        [
            new SchemaIndex("pk_users", IsPrimaryKey: true, IsUnique: true, "id"),
            new SchemaIndex("ix_users_normalized_email", IsPrimaryKey: false, IsUnique: true, "normalized_email"),
        ], ignoreOrder: true);
    }
}
