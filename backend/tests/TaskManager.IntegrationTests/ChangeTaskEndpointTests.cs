using System.Net;
using System.Net.Http.Json;
using TaskManager.Domain.Tasks;
using TaskManager.IntegrationTests.Infrastructure;

namespace TaskManager.IntegrationTests;

/// <summary><c>PUT</c> and <c>DELETE /api/tasks/{id}</c>.</summary>
public sealed class ChangeTaskEndpointTests(SqlServerContainerFixture sqlServer) : TaskApiTestBase(sqlServer)
{
    private static string Date(DateOnly date) => date.ToString("yyyy-MM-dd");

    private static string RouteOf(Guid id) => $"{TasksRoute}/{id}";

    private static object ValidUpdate() =>
        new { title = "New title", description = "New text", status = "InProgress", dueDate = Date(Today) };

    [Fact]
    public async Task A_valid_update_replaces_the_values_and_moves_the_update_time()
    {
        var user = await SignInAsync();
        var task = await StoreTaskAsync(user.Id);

        var response = await user.Client.PutAsJsonAsync(RouteOf(task.Id), ValidUpdate(), CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await ReadJsonAsync(response);
        body.GetProperty("id").GetGuid().ShouldBe(task.Id);
        body.GetProperty("title").GetString().ShouldBe("New title");
        body.GetProperty("description").GetString().ShouldBe("New text");
        body.GetProperty("status").GetString().ShouldBe("InProgress");
        body.GetProperty("dueDate").GetString().ShouldBe(Date(Today));
        body.GetProperty("createdAt").GetDateTimeOffset().ShouldBe(task.CreatedAt);
        body.GetProperty("updatedAt").GetDateTimeOffset().ShouldNotBe(task.CreatedAt);
        (await StoredTasksAsync(user.Id)).ShouldHaveSingleItem().Title.ShouldBe("New title");
    }

    // Created through the API, so that both times come from the same clock.
    [Fact]
    public async Task The_update_time_is_later_than_the_creation_time()
    {
        var user = await SignInAsync();
        var created = await ReadJsonAsync(await user.Client.PostAsJsonAsync(
            TasksRoute, new { title = "Task", dueDate = Date(Today) }, CancellationToken));

        var updated = await ReadJsonAsync(await user.Client.PutAsJsonAsync(
            RouteOf(created.GetProperty("id").GetGuid()), ValidUpdate(), CancellationToken));

        updated.GetProperty("createdAt").GetDateTimeOffset()
            .ShouldBe(created.GetProperty("createdAt").GetDateTimeOffset());
        updated.GetProperty("updatedAt").GetDateTimeOffset()
            .ShouldBeGreaterThan(updated.GetProperty("createdAt").GetDateTimeOffset());
    }

    [Fact]
    public async Task An_omitted_description_is_cleared()
    {
        var user = await SignInAsync();
        var task = await StoreTaskAsync(user.Id);

        var response = await user.Client.PutAsJsonAsync(
            RouteOf(task.Id), new { title = "Task", status = "Todo", dueDate = Date(Today) }, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await StoredTasksAsync(user.Id)).ShouldHaveSingleItem().Description.ShouldBeNull();
    }

    [Fact]
    public async Task An_overdue_task_can_be_completed_with_its_due_date_unchanged()
    {
        var user = await SignInAsync();
        var task = await StoreTaskAsync(user.Id, Today.AddDays(-30));

        var response = await user.Client.PutAsJsonAsync(
            RouteOf(task.Id),
            new { title = task.Title, status = "Done", dueDate = Date(task.DueDate) },
            CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await StoredTasksAsync(user.Id)).ShouldHaveSingleItem().Status.ShouldBe("Done");
    }

    [Fact]
    public async Task Moving_the_due_date_into_the_past_is_rejected_and_changes_nothing() =>
        await ShouldRejectUpdateAsync(
            new { title = "Task", status = "Todo", dueDate = Date(Today.AddDays(-2)) }, "dueDate");

    [Fact]
    public async Task An_empty_title_is_rejected_and_changes_nothing() =>
        await ShouldRejectUpdateAsync(new { title = "", status = "Todo", dueDate = Date(Today) }, "title");

    [Fact]
    public async Task A_missing_status_is_rejected_and_changes_nothing() =>
        await ShouldRejectUpdateAsync(new { title = "Task", dueDate = Date(Today) }, "status");

    [Fact]
    public async Task An_unknown_status_is_rejected_and_changes_nothing()
    {
        var user = await SignInAsync();
        var task = await StoreTaskAsync(user.Id);

        var response = await user.Client.PutAsJsonAsync(
            RouteOf(task.Id), new { title = "Task", status = "Archived", dueDate = Date(Today) }, CancellationToken);

        await response.ReadProblemAsync(HttpStatusCode.BadRequest);
        (await StoredTasksAsync(user.Id)).ShouldBe([Expected(task)]);
    }

    [Fact]
    public async Task Updating_an_unknown_id_gets_404()
    {
        var user = await SignInAsync();

        var response = await user.Client.PutAsJsonAsync(RouteOf(Guid.NewGuid()), ValidUpdate(), CancellationToken);

        await response.ReadProblemAsync(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Updating_another_users_task_gets_404_and_changes_nothing()
    {
        var user = await SignInAsync();
        var other = await SignInAsync();
        var theirs = await StoreTaskAsync(other.Id);

        var response = await user.Client.PutAsJsonAsync(RouteOf(theirs.Id), ValidUpdate(), CancellationToken);

        await response.ReadProblemAsync(HttpStatusCode.NotFound);
        (await StoredTasksAsync(other.Id)).ShouldBe([Expected(theirs)]);
    }

    [Fact]
    public async Task A_deleted_task_is_gone_and_cannot_be_deleted_again()
    {
        var user = await SignInAsync();
        var task = await StoreTaskAsync(user.Id);

        var response = await user.Client.DeleteAsync(RouteOf(task.Id), CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await response.Content.ReadAsByteArrayAsync(CancellationToken)).ShouldBeEmpty();
        await (await user.Client.GetAsync(RouteOf(task.Id), CancellationToken))
            .ReadProblemAsync(HttpStatusCode.NotFound);
        var list = await ReadJsonAsync(await user.Client.GetAsync(TasksRoute, CancellationToken));
        list.GetProperty("totalCount").GetInt32().ShouldBe(0);
        await (await user.Client.DeleteAsync(RouteOf(task.Id), CancellationToken))
            .ReadProblemAsync(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Deleting_another_users_task_gets_404_and_keeps_it()
    {
        var user = await SignInAsync();
        var other = await SignInAsync();
        var theirs = await StoreTaskAsync(other.Id, status: TaskItemStatus.Done);

        var response = await user.Client.DeleteAsync(RouteOf(theirs.Id), CancellationToken);

        await response.ReadProblemAsync(HttpStatusCode.NotFound);
        (await StoredTasksAsync(other.Id)).ShouldBe([Expected(theirs)]);
    }

    private async Task ShouldRejectUpdateAsync(object body, string field)
    {
        var user = await SignInAsync();
        var task = await StoreTaskAsync(user.Id);

        var response = await user.Client.PutAsJsonAsync(RouteOf(task.Id), body, CancellationToken);

        (await response.ReadProblemAsync(HttpStatusCode.BadRequest)).ErrorFields().ShouldBe([field]);
        (await StoredTasksAsync(user.Id)).ShouldBe([Expected(task)]);
    }
}
