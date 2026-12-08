using Dapper;
using Npgsql;
using TaskManager.IntegrationTests.Infrastructure;

namespace TaskManager.IntegrationTests;

/// <summary>The schema that the migrations create for accounts.</summary>
public class UsersSchemaTests(PostgresContainerFixture postgres)
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    private sealed record Column(string Name, string Type, int? MaxLength, string Nullable);

    [Fact]
    public async Task Users_table_has_the_designed_columns_and_lengths()
    {
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);

        var columns = await connection.QueryAsync<(string, string, int?, string)>(new CommandDefinition(
            """
            SELECT column_name::text, data_type::text, character_maximum_length::int, is_nullable::text
            FROM information_schema.columns
            WHERE table_schema = 'public' AND table_name = 'users'
            """,
            cancellationToken: CancellationToken));

        columns.Select(c => new Column(c.Item1, c.Item2, c.Item3, c.Item4)).ShouldBe(
        [
            new Column("id", "uuid", null, "NO"),
            new Column("email", "character varying", 254, "NO"),
            new Column("normalized_email", "character varying", 254, "NO"),
            new Column("display_name", "character varying", 100, "NO"),
            new Column("password_hash", "character varying", 255, "NO"),
            new Column("created_at", "timestamp with time zone", null, "NO"),
        ], ignoreOrder: true);
    }

    [Fact]
    public async Task Users_table_has_a_primary_key_on_id_and_a_unique_index_on_the_normalized_email()
    {
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);

        var indexes = await connection.QueryAsync<(string Name, string Definition)>(new CommandDefinition(
            "SELECT indexname::text, indexdef FROM pg_indexes WHERE schemaname = 'public' AND tablename = 'users'",
            cancellationToken: CancellationToken));

        var byName = indexes.ToDictionary(index => index.Name, index => index.Definition);
        byName.Keys.ShouldBe(["pk_users", "ix_users_normalized_email"], ignoreOrder: true);
        byName["pk_users"].ShouldContain("UNIQUE INDEX");
        byName["pk_users"].ShouldEndWith("(id)");
        byName["ix_users_normalized_email"].ShouldContain("UNIQUE INDEX");
        byName["ix_users_normalized_email"].ShouldEndWith("(normalized_email)");
    }
}
