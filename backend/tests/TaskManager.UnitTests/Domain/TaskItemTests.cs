using Bogus;
using TaskManager.Domain.Tasks;

namespace TaskManager.UnitTests.Domain;

public class TaskItemTests
{
    private static readonly DateTimeOffset CreatedAt = new(2026, 11, 28, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset UpdatedAt = CreatedAt.AddHours(3);

    private readonly Faker _faker = new();
    private readonly Guid _ownerId = Guid.NewGuid();
    private readonly DateOnly _dueDate = new(2026, 12, 5);

    [Fact]
    public void Create_keeps_the_given_values_and_sets_both_timestamps()
    {
        var title = _faker.Lorem.Sentence();
        var description = _faker.Lorem.Paragraph();

        var task = TaskItem.Create(_ownerId, title, description, TaskItemStatus.InProgress, _dueDate, CreatedAt);

        task.OwnerId.ShouldBe(_ownerId);
        task.Title.ShouldBe(title);
        task.Description.ShouldBe(description);
        task.Status.ShouldBe(TaskItemStatus.InProgress);
        task.DueDate.ShouldBe(_dueDate);
        task.CreatedAt.ShouldBe(CreatedAt);
        task.UpdatedAt.ShouldBe(CreatedAt);
    }

    [Fact]
    public void Create_generates_a_distinct_version_7_id()
    {
        var first = NewTask();
        var second = NewTask();

        first.Id.Version.ShouldBe(7);
        second.Id.ShouldNotBe(first.Id);
    }

    [Fact]
    public void Create_trims_the_title_and_keeps_a_description_as_given()
    {
        var task = TaskItem.Create(
            _ownerId, "  Buy milk  ", "  Two liters  ", TaskItemStatus.Todo, _dueDate, CreatedAt);

        task.Title.ShouldBe("Buy milk");
        task.Description.ShouldBe("  Two liters  ");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_turns_a_blank_description_into_null(string? description)
    {
        var task = TaskItem.Create(_ownerId, "Title", description, TaskItemStatus.Todo, _dueDate, CreatedAt);

        task.Description.ShouldBeNull();
    }

    [Fact]
    public void Update_replaces_the_editable_values_and_sets_the_update_time()
    {
        var task = NewTask();
        var (id, ownerId) = (task.Id, task.OwnerId);

        task.Update("  New title  ", "  New description ", TaskItemStatus.Done, _dueDate.AddDays(3), UpdatedAt);

        task.Title.ShouldBe("New title");
        task.Description.ShouldBe("  New description ");
        task.Status.ShouldBe(TaskItemStatus.Done);
        task.DueDate.ShouldBe(_dueDate.AddDays(3));
        task.UpdatedAt.ShouldBe(UpdatedAt);
        task.Id.ShouldBe(id);
        task.OwnerId.ShouldBe(ownerId);
        task.CreatedAt.ShouldBe(CreatedAt);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Update_turns_a_blank_description_into_null(string? description)
    {
        var task = NewTask();

        task.Update("Title", description, TaskItemStatus.Todo, _dueDate, UpdatedAt);

        task.Description.ShouldBeNull();
    }

    private TaskItem NewTask() =>
        TaskItem.Create(
            _ownerId, _faker.Lorem.Sentence(), _faker.Lorem.Sentence(), TaskItemStatus.Todo, _dueDate, CreatedAt);
}
