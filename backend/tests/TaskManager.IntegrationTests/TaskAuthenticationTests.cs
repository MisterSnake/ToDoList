using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Dapper;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Data.SqlClient;
using TaskManager.IntegrationTests.Infrastructure;

namespace TaskManager.IntegrationTests;

/// <summary>Every task endpoint needs a valid access token.</summary>
public sealed class TaskAuthenticationTests(SqlServerContainerFixture sqlServer) : TaskApiTestBase(sqlServer)
{
    public static TheoryData<string, string> EveryEndpointAndBadToken()
    {
        var cases = new TheoryData<string, string>();

        foreach (var method in new[] { "GET list", "GET", "POST", "PUT", "DELETE" })
        {
            foreach (var token in new[] { "none", "expired", "tampered" })
            {
                cases.Add(method, token);
            }
        }

        return cases;
    }

    [Theory]
    [MemberData(nameof(EveryEndpointAndBadToken))]
    public async Task A_request_without_a_valid_token_gets_401_and_changes_nothing(string endpoint, string tokenKind)
    {
        var user = await SignInAsync();
        var task = await StoreTaskAsync(user.Id);
        var token = tokenKind switch
        {
            "expired" => await ExpiredTokenAsync(user),
            "tampered" => Tampered(user.Token),
            _ => null,
        };
        using var request = RequestFor(endpoint, task.Id);

        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        var response = await Client.SendAsync(request, CancellationToken);

        var problem = await response.ReadProblemAsync(HttpStatusCode.Unauthorized);
        problem.GetRawText().ShouldNotContain(task.Title);
        (await StoredTasksAsync(user.Id)).ShouldBe([Expected(task)]);
    }

    [Fact]
    public async Task A_token_for_a_deleted_account_gets_401_on_create_and_creates_nothing()
    {
        var user = await SignInAsync();
        await using var connection = new SqlConnection(ConnectionString);
        await connection.ExecuteAsync(new CommandDefinition(
            "DELETE FROM users WHERE id = @id", new { user.Id }, cancellationToken: CancellationToken));

        var response = await user.Client.PostAsJsonAsync(
            TasksRoute, new { title = "Orphan", dueDate = Today }, CancellationToken);

        await response.ReadProblemAsync(HttpStatusCode.Unauthorized);
        (await StoredTasksAsync(user.Id)).ShouldBeEmpty();
    }

    private static HttpRequestMessage RequestFor(string endpoint, Guid taskId)
    {
        var body = JsonContent.Create(new { title = "Changed", status = "Done", dueDate = Today });

        return endpoint switch
        {
            "GET list" => new HttpRequestMessage(HttpMethod.Get, TasksRoute),
            "GET" => new HttpRequestMessage(HttpMethod.Get, $"{TasksRoute}/{taskId}"),
            "POST" => new HttpRequestMessage(HttpMethod.Post, TasksRoute) { Content = body },
            "PUT" => new HttpRequestMessage(HttpMethod.Put, $"{TasksRoute}/{taskId}") { Content = body },
            _ => new HttpRequestMessage(HttpMethod.Delete, $"{TasksRoute}/{taskId}"),
        };
    }

    // Issued by an API whose clock is behind by more than the lifetime of a token and the tolerated skew.
    private async Task<string> ExpiredTokenAsync(SignedInUser user)
    {
        await using var pastFactory = Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            services => services.AddSingleton<TimeProvider>(new ShiftedTimeProvider(TimeSpan.FromMinutes(-61)))));
        using var pastClient = pastFactory.CreateClient();
        var login = await ReadJsonAsync(await pastClient.LoginAsync(user.Email, user.Password));

        return login.GetProperty("accessToken").GetString()!;
    }

    // Changes the first character of the signature. The last one has unused bits.
    private static string Tampered(string token)
    {
        var characters = token.ToCharArray();
        var first = token.LastIndexOf('.') + 1;
        characters[first] = characters[first] == 'A' ? 'B' : 'A';
        return new string(characters);
    }

    private sealed class ShiftedTimeProvider(TimeSpan shift) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => System.GetUtcNow() + shift;
    }
}
