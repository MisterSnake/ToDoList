using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Data.SqlClient;
using TaskManager.Domain.Tasks;

namespace TaskManager.IntegrationTests.Infrastructure;

/// <summary>The real API over the test database, with helpers to sign users in and to look at stored tasks.</summary>
public abstract class TaskApiTestBase : IAsyncDisposable
{
    protected const string TasksRoute = "/api/tasks";

    protected TaskApiTestBase(SqlServerContainerFixture sqlServer)
    {
        ConnectionString = sqlServer.ConnectionString;
        Factory = new ApiFactory(ConnectionString);
        Client = Factory.CreateClient();
        Storage = InfrastructureServices.Build(ConnectionString);
    }

    protected static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    /// <summary>The date the API takes for today.</summary>
    protected static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    protected string ConnectionString { get; }

    protected ApiFactory Factory { get; }

    /// <summary>A client without a token.</summary>
    protected HttpClient Client { get; }

    /// <summary>Direct access to the write side, to arrange tasks that the API would refuse to create.</summary>
    protected ServiceProvider Storage { get; }

    protected sealed record SignedInUser(Guid Id, string Email, string Password, string Token, HttpClient Client);

    protected async Task<SignedInUser> SignInAsync()
    {
        var (email, password) = (TestData.UniqueEmail(), TestData.Password());
        (await Client.RegisterAsync(email, TestData.DisplayName(), password)).EnsureSuccessStatusCode();
        var login = await ReadJsonAsync(await Client.LoginAsync(email, password));
        var token = login.GetProperty("accessToken").GetString()!;

        var client = Factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return new SignedInUser(
            login.GetProperty("user").GetProperty("id").GetGuid(), email, password, token, client);
    }

    protected async Task<TaskItem> StoreTaskAsync(
        Guid ownerId, DateOnly? dueDate = null, TaskItemStatus status = TaskItemStatus.Todo)
    {
        var task = TaskData.Task(ownerId, dueDate ?? Today.AddDays(10), status);
        await Storage.AddTasksAsync(task);
        return task;
    }

    protected sealed record StoredTask(Guid Id, string Title, string? Description, string Status, DateTime DueDate);

    protected static StoredTask Expected(TaskItem task) =>
        new(task.Id, task.Title, task.Description, task.Status.ToString(),
            task.DueDate.ToDateTime(TimeOnly.MinValue));

    protected async Task<StoredTask[]> StoredTasksAsync(Guid ownerId)
    {
        await using var connection = new SqlConnection(ConnectionString);
        var rows = await connection.QueryAsync<(Guid, string, string?, string, DateTime)>(new CommandDefinition(
            """
            SELECT id, title, description, status, CAST(due_date AS datetime2)
            FROM tasks WHERE owner_id = @ownerId ORDER BY due_date, created_at, id
            """,
            new { ownerId },
            cancellationToken: CancellationToken));

        return rows.Select(row => new StoredTask(row.Item1, row.Item2, row.Item3, row.Item4, row.Item5)).ToArray();
    }

    protected static Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);

    public async ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        await Storage.DisposeAsync();
        await Factory.DisposeAsync();
    }
}
