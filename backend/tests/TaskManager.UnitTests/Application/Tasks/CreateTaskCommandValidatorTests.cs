using TaskManager.Application.Tasks.Create;
using TaskManager.Domain.Tasks;
using TaskManager.UnitTests.Application.Users;

namespace TaskManager.UnitTests.Application.Tasks;

public class CreateTaskCommandValidatorTests
{
    private readonly CreateTaskCommandValidator _validator = new(new FixedTimeProvider(TaskInputs.Now));

    private static CreateTaskCommand ValidCommand() =>
        new(Guid.NewGuid(), TaskInputs.Title(), TaskInputs.Description(), TaskItemStatus.Todo, TaskInputs.Today);

    [Fact]
    public void A_valid_command_passes() => _validator.Validate(ValidCommand()).IsValid.ShouldBeTrue();

    [Fact]
    public void Status_and_description_are_optional() =>
        _validator.Validate(ValidCommand() with { Status = null, Description = null }).IsValid.ShouldBeTrue();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_missing_or_blank_title_fails(string? title) =>
        ShouldFailOnlyOn(ValidCommand() with { Title = title }, "Title");

    [Fact]
    public void The_title_limit_applies_after_trimming()
    {
        _validator.Validate(ValidCommand() with { Title = $"  {new string('a', 200)}  " }).IsValid.ShouldBeTrue();
        ShouldFailOnlyOn(ValidCommand() with { Title = new string('a', 201) }, "Title");
    }

    [Fact]
    public void A_description_over_2000_characters_fails()
    {
        _validator.Validate(ValidCommand() with { Description = new string('a', 2000) }).IsValid.ShouldBeTrue();
        ShouldFailOnlyOn(ValidCommand() with { Description = new string('a', 2001) }, "Description");
    }

    [Fact]
    public void An_undefined_status_fails() =>
        ShouldFailOnlyOn(ValidCommand() with { Status = (TaskItemStatus)99 }, "Status");

    [Fact]
    public void A_missing_due_date_fails() => ShouldFailOnlyOn(ValidCommand() with { DueDate = null }, "DueDate");

    [Fact]
    public void A_due_date_two_days_before_utc_today_fails() =>
        ShouldFailOnlyOn(ValidCommand() with { DueDate = TaskInputs.Today.AddDays(-2) }, "DueDate");

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Utc_today_and_yesterday_pass(int daysFromToday) =>
        _validator.Validate(ValidCommand() with { DueDate = TaskInputs.Today.AddDays(daysFromToday) })
            .IsValid.ShouldBeTrue();

    [Fact]
    public void Today_is_the_utc_date_whatever_the_offset_of_the_clock()
    {
        // 23:00 on the 27th at -03:00 is already the 28th in UTC.
        var validator = new CreateTaskCommandValidator(
            new FixedTimeProvider(new DateTimeOffset(2026, 11, 28, 2, 0, 0, TimeSpan.Zero)));

        validator.Validate(ValidCommand() with { DueDate = new DateOnly(2026, 11, 26) }).IsValid.ShouldBeFalse();
    }

    private void ShouldFailOnlyOn(CreateTaskCommand command, string property) =>
        _validator.Validate(command).Errors.ShouldHaveSingleItem().PropertyName.ShouldBe(property);
}
