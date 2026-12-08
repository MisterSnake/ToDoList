using Dapper;
using Microsoft.Data.SqlClient;
using TaskManager.IntegrationTests.Infrastructure;

namespace TaskManager.IntegrationTests;

/// <summary>The schema that the migrations create for tasks.</summary>
public class TasksSchemaTests(SqlServerContainerFixture sqlServer)
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Tasks_table_has_the_designed_columns_lengths_and_nullability()
    {
        await using var connection = new SqlConnection(sqlServer.ConnectionString);

        var columns = await connection.ColumnsAsync("tasks");

        columns.ShouldBe(
        [
            new SchemaColumn("id", "uniqueidentifier", null, "NO"),
            new SchemaColumn("owner_id", "uniqueidentifier", null, "NO"),
            new SchemaColumn("title", "nvarchar", 200, "NO"),
            new SchemaColumn("description", "nvarchar", 2000, "YES"),
            new SchemaColumn("status", "nvarchar", 20, "NO"),
            new SchemaColumn("due_date", "date", null, "NO"),
            new SchemaColumn("created_at", "datetimeoffset", null, "NO"),
            new SchemaColumn("updated_at", "datetimeoffset", null, "NO"),
        ], ignoreOrder: true);
    }

    [Fact]
    public async Task Tasks_table_has_the_designed_constraints()
    {
        await using var connection = new SqlConnection(sqlServer.ConnectionString);

        var constraints = (await connection.QueryAsync<(string Name, string Type)>(new CommandDefinition(
                """
                SELECT name, RTRIM(type) FROM sys.objects
                WHERE parent_object_id = OBJECT_ID('dbo.tasks') AND type IN ('PK', 'F', 'C')
                """,
                cancellationToken: CancellationToken)))
            .ToDictionary(constraint => constraint.Name, constraint => constraint.Type);
        var foreignKey = await connection.QuerySingleAsync<(string, string, string, string)>(new CommandDefinition(
            """
            SELECT COL_NAME(fkc.parent_object_id, fkc.parent_column_id), OBJECT_NAME(fkc.referenced_object_id),
                COL_NAME(fkc.referenced_object_id, fkc.referenced_column_id), fk.delete_referential_action_desc
            FROM sys.foreign_keys fk
            JOIN sys.foreign_key_columns fkc ON fkc.constraint_object_id = fk.object_id
            WHERE fk.name = 'fk_tasks_users_owner_id'
            """,
            cancellationToken: CancellationToken));
        var check = await connection.ExecuteScalarAsync<string>(new CommandDefinition(
            "SELECT definition FROM sys.check_constraints WHERE name = 'ck_tasks_status'",
            cancellationToken: CancellationToken));

        constraints.ShouldBe(
            new Dictionary<string, string>
            {
                ["pk_tasks"] = "PK",
                ["fk_tasks_users_owner_id"] = "F",
                ["ck_tasks_status"] = "C",
            },
            ignoreOrder: true);
        foreignKey.ShouldBe(("owner_id", "users", "id", "CASCADE"));
        check.ShouldNotBeNull();
        check.ShouldContain("'Todo'");
        check.ShouldContain("'InProgress'");
        check.ShouldContain("'Done'");
    }

    [Fact]
    public async Task Tasks_table_has_the_index_that_serves_the_sorted_list_of_one_owner()
    {
        await using var connection = new SqlConnection(sqlServer.ConnectionString);

        var indexes = await connection.IndexesAsync("tasks");

        indexes.ShouldBe(
        [
            new SchemaIndex("pk_tasks", IsPrimaryKey: true, IsUnique: true, "id"),
            new SchemaIndex(
                "ix_tasks_owner_id_due_date_created_at",
                IsPrimaryKey: false,
                IsUnique: false,
                "owner_id, due_date, created_at, id"),
        ], ignoreOrder: true);
    }
}
