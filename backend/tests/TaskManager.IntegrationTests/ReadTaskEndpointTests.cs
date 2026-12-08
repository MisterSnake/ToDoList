using System.Net;
using System.Text.Json;
using TaskManager.Domain.Tasks;
using TaskManager.IntegrationTests.Infrastructure;

namespace TaskManager.IntegrationTests;

/// <summary><c>GET /api/tasks/{id}</c> and <c>GET /api/tasks</c>.</summary>
public sealed class ReadTaskEndpointTests(SqlServerContainerFixture sqlServer) : TaskApiTestBase(sqlServer)
{
    [Fact]
    public async Task The_owner_can_read_a_task()
    {
        var user = await SignInAsync();
        var task = await StoreTaskAsync(user.Id, status: TaskItemStatus.InProgress);

        var response = await user.Client.GetAsync($"{TasksRoute}/{task.Id}", CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await ReadJsonAsync(response);
        body.GetProperty("id").GetGuid().ShouldBe(task.Id);
        body.GetProperty("title").GetString().ShouldBe(task.Title);
        body.GetProperty("description").GetString().ShouldBe(task.Description);
        body.GetProperty("status").GetString().ShouldBe("InProgress");
        body.GetProperty("dueDate").GetString().ShouldBe(task.DueDate.ToString("yyyy-MM-dd"));
        body.GetProperty("createdAt").GetDateTimeOffset().ShouldBe(task.CreatedAt);
        body.TryGetProperty("ownerId", out _).ShouldBeFalse();
    }

    // Nothing in the answer may reveal that the id of another user's task exists.
    [Fact]
    public async Task Another_users_task_answers_exactly_like_an_unknown_id()
    {
        var user = await SignInAsync();
        var other = await SignInAsync();
        var theirs = await StoreTaskAsync(other.Id);

        var forTheirs = await user.Client.GetAsync($"{TasksRoute}/{theirs.Id}", CancellationToken);
        var forUnknown = await user.Client.GetAsync($"{TasksRoute}/{Guid.NewGuid()}", CancellationToken);

        var theirsProblem = await forTheirs.ReadProblemAsync(HttpStatusCode.NotFound);
        var unknownProblem = await forUnknown.ReadProblemAsync(HttpStatusCode.NotFound);
        theirsProblem.GetProperty("title").GetString().ShouldBe("Task not found");
        WithoutTraceId(theirsProblem).ShouldBe(WithoutTraceId(unknownProblem));
    }

    [Fact]
    public async Task A_malformed_id_gets_404()
    {
        var user = await SignInAsync();

        var response = await user.Client.GetAsync($"{TasksRoute}/not-an-id", CancellationToken);

        await response.ReadProblemAsync(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("", 1, 20, 20)]
    [InlineData("?page=2&pageSize=20", 2, 20, 5)]
    [InlineData("?page=5&pageSize=20", 5, 20, 0)]
    [InlineData("?pageSize=100", 1, 100, 25)]
    public async Task The_list_returns_one_page_and_the_total(string query, int page, int pageSize, int items)
    {
        var user = await SignInAsync();
        for (var day = 0; day < 25; day++)
        {
            await StoreTaskAsync(user.Id, Today.AddDays(day));
        }

        var body = await ListAsync(user, query);

        body.EnumerateObject().Select(property => property.Name)
            .ShouldBe(["items", "page", "pageSize", "totalCount"], ignoreOrder: true);
        body.GetProperty("items").GetArrayLength().ShouldBe(items);
        body.GetProperty("page").GetInt32().ShouldBe(page);
        body.GetProperty("pageSize").GetInt32().ShouldBe(pageSize);
        body.GetProperty("totalCount").GetInt32().ShouldBe(25);
    }

    [Fact]
    public async Task A_user_without_tasks_gets_an_empty_list()
    {
        var user = await SignInAsync();

        var body = await ListAsync(user);

        body.GetProperty("items").GetArrayLength().ShouldBe(0);
        body.GetProperty("totalCount").GetInt32().ShouldBe(0);
    }

    [Fact]
    public async Task The_list_is_ordered_by_due_date_then_creation_time()
    {
        var user = await SignInAsync();
        var later = TaskData.Task(user.Id, Today.AddDays(5));
        var secondCreated = TaskData.Task(user.Id, Today.AddDays(1), createdAt: TaskData.CreatedAt.AddMinutes(1));
        var firstCreated = TaskData.Task(user.Id, Today.AddDays(1));
        await Storage.AddTasksAsync(later, secondCreated, firstCreated);

        var body = await ListAsync(user);

        Ids(body).ShouldBe([firstCreated.Id, secondCreated.Id, later.Id]);
    }

    [Fact]
    public async Task The_list_can_be_filtered_by_status()
    {
        var user = await SignInAsync();
        for (var i = 0; i < 3; i++)
        {
            await StoreTaskAsync(user.Id);
        }

        var done = new[]
        {
            await StoreTaskAsync(user.Id, Today.AddDays(1), TaskItemStatus.Done),
            await StoreTaskAsync(user.Id, Today.AddDays(2), TaskItemStatus.Done),
        };

        var body = await ListAsync(user, "?status=Done");

        Ids(body).ShouldBe(done.Select(task => task.Id));
        body.GetProperty("totalCount").GetInt32().ShouldBe(2);
    }

    [Fact]
    public async Task The_list_holds_and_counts_only_the_callers_tasks()
    {
        var user = await SignInAsync();
        var other = await SignInAsync();
        var mine = await StoreTaskAsync(user.Id);
        await StoreTaskAsync(other.Id);

        var body = await ListAsync(user);

        Ids(body).ShouldBe([mine.Id]);
        body.GetProperty("totalCount").GetInt32().ShouldBe(1);
    }

    [Theory]
    [InlineData("?page=0&pageSize=101", new[] { "page", "pageSize" })]
    [InlineData("?status=Archived", new[] { "status" })]
    [InlineData("?status=done", new[] { "status" })]
    public async Task Invalid_query_values_get_400_with_an_entry_for_each(string query, string[] fields)
    {
        var user = await SignInAsync();

        var response = await user.Client.GetAsync(TasksRoute + query, CancellationToken);

        (await response.ReadProblemAsync(HttpStatusCode.BadRequest)).ErrorFields()
            .ShouldBe(fields, ignoreOrder: true);
    }

    [Fact]
    public async Task A_page_that_is_not_a_number_gets_400()
    {
        var user = await SignInAsync();

        var response = await user.Client.GetAsync($"{TasksRoute}?page=two", CancellationToken);

        await response.ReadProblemAsync(HttpStatusCode.BadRequest);
    }

    private async Task<JsonElement> ListAsync(SignedInUser user, string query = "")
    {
        var response = await user.Client.GetAsync(TasksRoute + query, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await ReadJsonAsync(response);
    }

    private static Guid[] Ids(JsonElement page) =>
        page.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid()).ToArray();

    private static string[] WithoutTraceId(JsonElement problem) =>
        problem.EnumerateObject()
            .Where(property => property.Name != "traceId")
            .Select(property => $"{property.Name}={property.Value}")
            .ToArray();
}
