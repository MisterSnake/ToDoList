using TaskManager.Application.Tasks.List;

namespace TaskManager.UnitTests.Application.Tasks;

public class ListTasksQueryValidatorTests
{
    private readonly ListTasksQueryValidator _validator = new();

    private static ListTasksQuery Query() => new(Guid.NewGuid());

    [Fact]
    public void The_defaults_are_page_1_of_20_without_a_status()
    {
        var query = Query();

        query.Page.ShouldBe(1);
        query.PageSize.ShouldBe(20);
        query.Status.ShouldBeNull();
        _validator.Validate(query).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void Page_0_fails() => ShouldFailOnlyOn(Query() with { Page = 0 }, "Page");

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public void A_page_size_outside_1_to_100_fails(int pageSize) =>
        ShouldFailOnlyOn(Query() with { PageSize = pageSize }, "PageSize");

    [Theory]
    [InlineData(1)]
    [InlineData(100)]
    public void A_page_size_of_1_to_100_passes(int pageSize) =>
        _validator.Validate(Query() with { PageSize = pageSize }).IsValid.ShouldBeTrue();

    // Status names are matched exactly, as they appear in JSON. Numbers are not names.
    [Theory]
    [InlineData("Archived")]
    [InlineData("done")]
    [InlineData("2")]
    [InlineData("Todo,Done")]
    [InlineData("")]
    public void An_unknown_status_fails(string status) =>
        ShouldFailOnlyOn(Query() with { Status = status }, "Status");

    [Theory]
    [InlineData("Todo")]
    [InlineData("InProgress")]
    [InlineData("Done")]
    public void A_status_name_passes(string status) =>
        _validator.Validate(Query() with { Status = status }).IsValid.ShouldBeTrue();

    private void ShouldFailOnlyOn(ListTasksQuery query, string property) =>
        _validator.Validate(query).Errors.ShouldHaveSingleItem().PropertyName.ShouldBe(property);
}
