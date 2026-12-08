using TaskManager.Application.Tasks.Update;
using TaskManager.Domain.Tasks;

namespace TaskManager.UnitTests.Application.Tasks;

public class UpdateTaskCommandValidatorTests
{
    private readonly UpdateTaskCommandValidator _validator = new();

    private static UpdateTaskCommand ValidCommand() =>
        new(
            Guid.NewGuid(), Guid.NewGuid(), TaskInputs.Title(), TaskInputs.Description(), TaskItemStatus.Done,
            TaskInputs.Today);

    [Fact]
    public void A_valid_command_passes() => _validator.Validate(ValidCommand()).IsValid.ShouldBeTrue();

    [Fact]
    public void A_past_due_date_is_not_rejected_here() =>
        _validator.Validate(ValidCommand() with { DueDate = new DateOnly(2001, 1, 1) }).IsValid.ShouldBeTrue();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_missing_or_blank_title_fails(string? title) =>
        ShouldFailOnlyOn(ValidCommand() with { Title = title }, "Title");

    [Fact]
    public void A_title_over_200_characters_fails() =>
        ShouldFailOnlyOn(ValidCommand() with { Title = new string('a', 201) }, "Title");

    [Fact]
    public void A_description_over_2000_characters_fails() =>
        ShouldFailOnlyOn(ValidCommand() with { Description = new string('a', 2001) }, "Description");

    // A PUT replaces the task, so unlike a create it has no default status.
    [Theory]
    [InlineData(null)]
    [InlineData((TaskItemStatus)99)]
    public void A_missing_or_undefined_status_fails(TaskItemStatus? status) =>
        ShouldFailOnlyOn(ValidCommand() with { Status = status }, "Status");

    [Fact]
    public void A_missing_due_date_fails() => ShouldFailOnlyOn(ValidCommand() with { DueDate = null }, "DueDate");

    private void ShouldFailOnlyOn(UpdateTaskCommand command, string property) =>
        _validator.Validate(command).Errors.ShouldHaveSingleItem().PropertyName.ShouldBe(property);
}
