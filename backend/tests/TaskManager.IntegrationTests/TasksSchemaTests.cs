using Dapper;
using Npgsql;
using TaskManager.IntegrationTests.Infrastructure;

namespace TaskManager.IntegrationTests;

/// <summary>The schema that the migrations create for tasks.</summary>
public class TasksSchemaTests(PostgresContainerFixture postgres)
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    private sealed record Column(string Name, string Type, int? MaxLength, string Nullable);

    [Fact]
    public async Task Tasks_table_has_the_designed_columns_lengths_and_nullability()
    {
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);

        var columns = await connection.QueryAsync<(string, string, int?, string)>(new CommandDefinition(
            """
            SELECT column_name::text, data_type::text, character_maximum_length::int, is_nullable::text
            FROM information_schema.columns
            WHERE table_schema = 'public' AND table_name = 'tasks'
            """,
            cancellationToken: CancellationToken));

        columns.Select(c => new Column(c.Item1, c.Item2, c.Item3, c.Item4)).ShouldBe(
        [
            new Column("id", "uuid", null, "NO"),
            new Column("owner_id", "uuid", null, "NO"),
            new Column("title", "character varying", 200, "NO"),
            new Column("description", "character varying", 2000, "YES"),
            new Column("status", "character varying", 20, "NO"),
            new Column("due_date", "date", null, "NO"),
            new Column("created_at", "timestamp with time zone", null, "NO"),
            new Column("updated_at", "timestamp with time zone", null, "NO"),
        ], ignoreOrder: true);
    }

    [Fact]
    public async Task Tasks_table_has_the_designed_constraints()
    {
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);

        var constraints = (await connection.QueryAsync<(string Name, string Definition)>(new CommandDefinition(
                """
                SELECT conname::text, pg_get_constraintdef(oid)
                FROM pg_constraint
                WHERE conrelid = to_regclass('public.tasks') AND contype IN ('p', 'f', 'c')
                """,
                cancellationToken: CancellationToken)))
            .ToDictionary(constraint => constraint.Name, constraint => constraint.Definition);

        constraints.Keys.ShouldBe(["pk_tasks", "fk_tasks_users_owner_id", "ck_tasks_status"], ignoreOrder: true);
        constraints["pk_tasks"].ShouldBe("PRIMARY KEY (id)");
        constraints["fk_tasks_users_owner_id"]
            .ShouldBe("FOREIGN KEY (owner_id) REFERENCES users(id) ON DELETE CASCADE");
        constraints["ck_tasks_status"].ShouldContain("'Todo'");
        constraints["ck_tasks_status"].ShouldContain("'InProgress'");
        constraints["ck_tasks_status"].ShouldContain("'Done'");
    }

    [Fact]
    public async Task Tasks_table_has_the_index_that_serves_the_sorted_list_of_one_owner()
    {
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);

        var indexes = await connection.QueryAsync<(string Name, string Definition)>(new CommandDefinition(
            "SELECT indexname::text, indexdef FROM pg_indexes WHERE schemaname = 'public' AND tablename = 'tasks'",
            cancellationToken: CancellationToken));

        var byName = indexes.ToDictionary(index => index.Name, index => index.Definition);
        byName.Keys.ShouldBe(["pk_tasks", "ix_tasks_owner_id_due_date_created_at"], ignoreOrder: true);
        byName["ix_tasks_owner_id_due_date_created_at"].ShouldEndWith("(owner_id, due_date, created_at, id)");
    }
}
