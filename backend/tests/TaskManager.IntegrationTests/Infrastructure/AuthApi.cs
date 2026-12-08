using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dapper;
using Microsoft.Data.SqlClient;

namespace TaskManager.IntegrationTests.Infrastructure;

/// <summary>Calls to the auth endpoints and the assertions that their tests share.</summary>
public static class AuthApi
{
    public const string RegisterRoute = "/api/auth/register";
    public const string LoginRoute = "/api/auth/login";
    public const string MeRoute = "/api/auth/me";

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    public static Task<HttpResponseMessage> RegisterAsync(
        this HttpClient client, string? email, string? displayName, string? password) =>
        client.PostAsJsonAsync(RegisterRoute, new { email, displayName, password }, CancellationToken);

    public static Task<HttpResponseMessage> LoginAsync(this HttpClient client, string? email, string? password) =>
        client.PostAsJsonAsync(LoginRoute, new { email, password }, CancellationToken);

    /// <summary>Asserts the shape every error response must have and returns its body.</summary>
    public static async Task<JsonElement> ReadProblemAsync(this HttpResponseMessage response, HttpStatusCode expected)
    {
        response.StatusCode.ShouldBe(expected);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");

        var body = await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
        body.GetProperty("type").GetString().ShouldNotBeNullOrWhiteSpace();
        body.GetProperty("title").GetString().ShouldNotBeNullOrWhiteSpace();
        body.GetProperty("status").GetInt32().ShouldBe((int)expected);
        body.GetProperty("traceId").GetString().ShouldNotBeNullOrWhiteSpace();
        return body;
    }

    public static string[] ErrorFields(this JsonElement problem) =>
        problem.GetProperty("errors").EnumerateObject().Select(field => field.Name).ToArray();

    /// <summary>The rows stored for an email, matched the way the API matches accounts.</summary>
    public static async Task<StoredUser[]> StoredUsersAsync(string connectionString, string email)
    {
        await using var connection = new SqlConnection(connectionString);
        var rows = await connection.QueryAsync<(Guid, string, string, string, DateTimeOffset)>(new CommandDefinition(
            """
            SELECT id, email, display_name, password_hash, created_at
            FROM users WHERE normalized_email = @normalizedEmail
            """,
            new { normalizedEmail = email.Trim().ToLowerInvariant() },
            cancellationToken: CancellationToken));

        return rows.Select(row => new StoredUser(row.Item1, row.Item2, row.Item3, row.Item4, row.Item5)).ToArray();
    }
}

public sealed record StoredUser(Guid Id, string Email, string DisplayName, string PasswordHash, DateTimeOffset CreatedAt);
