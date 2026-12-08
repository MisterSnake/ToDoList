using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using TaskManager.IntegrationTests.Infrastructure;

namespace TaskManager.IntegrationTests;

/// <summary><c>POST /api/tasks</c>.</summary>
public sealed class CreateTaskEndpointTests(SqlServerContainerFixture sqlServer) : TaskApiTestBase(sqlServer)
{
    private static string Date(DateOnly date) => date.ToString("yyyy-MM-dd");

    [Fact]
    public async Task A_valid_task_is_created_and_can_be_read_at_its_location()
    {
        var user = await SignInAsync();

        var response = await user.Client.PostAsJsonAsync(
            TasksRoute, new { title = "Buy milk", dueDate = Date(Today) }, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var task = await ReadJsonAsync(response);
        var id = task.GetProperty("id").GetGuid();
        response.Headers.Location!.ToString().ShouldBe($"{TasksRoute}/{id}");
        task.EnumerateObject().Select(property => property.Name).ShouldBe(
            ["id", "title", "description", "status", "dueDate", "createdAt", "updatedAt"], ignoreOrder: true);
        task.GetProperty("title").GetString().ShouldBe("Buy milk");
        task.GetProperty("status").GetString().ShouldBe("Todo");
        task.GetProperty("dueDate").GetString().ShouldBe(Date(Today));
        task.GetProperty("description").ValueKind.ShouldBe(JsonValueKind.Null);
        task.GetProperty("updatedAt").GetString().ShouldBe(task.GetProperty("createdAt").GetString());

        var read = await user.Client.GetAsync(response.Headers.Location, CancellationToken);

        read.StatusCode.ShouldBe(HttpStatusCode.OK);
        var stored = await ReadJsonAsync(read);
        foreach (var name in new[] { "id", "title", "description", "status", "dueDate" })
        {
            stored.GetProperty(name).ToString().ShouldBe(task.GetProperty(name).ToString(), name);
        }

        // The same instant; only the text of the offset may differ.
        foreach (var name in new[] { "createdAt", "updatedAt" })
        {
            stored.GetProperty(name).GetDateTimeOffset().ShouldBe(task.GetProperty(name).GetDateTimeOffset(), name);
        }
    }

    [Fact]
    public async Task An_explicit_status_is_kept()
    {
        var user = await SignInAsync();

        var response = await user.Client.PostAsJsonAsync(
            TasksRoute, new { title = "Task", status = "InProgress", dueDate = Date(Today) }, CancellationToken);

        (await ReadJsonAsync(response)).GetProperty("status").GetString().ShouldBe("InProgress");
    }

    [Fact]
    public async Task The_owner_comes_from_the_token_and_an_owner_in_the_body_is_ignored()
    {
        var user = await SignInAsync();
        var other = await SignInAsync();

        var response = await user.Client.PostAsJsonAsync(
            TasksRoute,
            new { title = "Mine", dueDate = Date(Today), ownerId = other.Id, userId = other.Id },
            CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await StoredTasksAsync(user.Id)).ShouldHaveSingleItem().Title.ShouldBe("Mine");
        (await StoredTasksAsync(other.Id)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Values_are_trimmed_and_a_blank_description_is_not_stored()
    {
        var user = await SignInAsync();

        await user.Client.PostAsJsonAsync(
            TasksRoute,
            new { title = "  Buy milk  ", description = "   ", dueDate = Date(Today) },
            CancellationToken);

        var stored = (await StoredTasksAsync(user.Id)).ShouldHaveSingleItem();
        stored.Title.ShouldBe("Buy milk");
        stored.Description.ShouldBeNull();
    }

    [Fact]
    public async Task A_due_date_one_day_before_utc_today_is_accepted()
    {
        var user = await SignInAsync();

        var response = await user.Client.PostAsJsonAsync(
            TasksRoute, new { title = "Task", dueDate = Date(Today.AddDays(-1)) }, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task A_missing_title_and_due_date_are_both_reported() =>
        await ShouldRejectFieldsAsync(new { title = "" }, "title", "dueDate");

    [Fact]
    public async Task A_title_of_spaces_is_rejected() =>
        await ShouldRejectFieldsAsync(new { title = "   ", dueDate = Date(Today) }, "title");

    [Fact]
    public async Task A_title_and_description_that_are_too_long_are_both_reported() =>
        await ShouldRejectFieldsAsync(
            new { title = new string('a', 201), description = new string('b', 2001), dueDate = Date(Today) },
            "title",
            "description");

    [Fact]
    public async Task A_due_date_two_days_before_utc_today_is_rejected() =>
        await ShouldRejectFieldsAsync(new { title = "Task", dueDate = Date(Today.AddDays(-2)) }, "dueDate");

    [Theory]
    [InlineData("""{"title":"Task","status":"Archived","dueDate":"2999-01-01"}""")]
    // A number is not one of the three strings, even when it matches one internally.
    [InlineData("""{"title":"Task","status":1,"dueDate":"2999-01-01"}""")]
    [InlineData("""{"title":"Task","dueDate":"2026-02-30"}""")]
    [InlineData("""{"title":"Task","dueDate":"tomorrow"}""")]
    [InlineData("not json")]
    public async Task An_unreadable_value_gets_400_and_creates_nothing(string body)
    {
        var user = await SignInAsync();
        using var content = new StringContent(body, Encoding.UTF8, "application/json");

        var response = await user.Client.PostAsync(TasksRoute, content, CancellationToken);

        await response.ReadProblemAsync(HttpStatusCode.BadRequest);
        (await StoredTasksAsync(user.Id)).ShouldBeEmpty();
    }

    [Fact]
    public async Task A_body_over_16_KB_gets_413_and_creates_nothing()
    {
        var user = await SignInAsync();

        // Valid apart from its size, which a property that the API ignores makes up.
        var response = await user.Client.PostAsJsonAsync(
            TasksRoute,
            new { title = "Task", dueDate = Date(Today), padding = new string('x', 16 * 1024) },
            CancellationToken);

        await response.ReadProblemAsync(HttpStatusCode.RequestEntityTooLarge);
        (await StoredTasksAsync(user.Id)).ShouldBeEmpty();
    }

    // The limit leaves room for the longest valid task, even when every character needs several bytes.
    [Fact]
    public async Task The_longest_valid_task_fits_in_the_limit()
    {
        var user = await SignInAsync();
        var body = JsonSerializer.Serialize(
            new { title = new string('é', 200), description = new string('é', 2000), dueDate = Date(Today) },
            new JsonSerializerOptions
            {
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            });
        using var content = new StringContent(body, Encoding.UTF8, "application/json");

        var response = await user.Client.PostAsync(TasksRoute, content, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    private async Task ShouldRejectFieldsAsync(object body, params string[] fields)
    {
        var user = await SignInAsync();

        var response = await user.Client.PostAsJsonAsync(TasksRoute, body, CancellationToken);

        var problem = await response.ReadProblemAsync(HttpStatusCode.BadRequest);
        problem.ErrorFields().ShouldBe(fields, ignoreOrder: true);
        (await StoredTasksAsync(user.Id)).ShouldBeEmpty();
    }
}
