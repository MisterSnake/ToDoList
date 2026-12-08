using TaskManager.Application.Tasks;

namespace TaskManager.UnitTests.Application.Tasks;

public class DueDatePolicyTests
{
    private static readonly DateOnly TodayUtc = new(2026, 11, 28);

    [Theory]
    [InlineData(1, true)]
    [InlineData(0, true)]
    [InlineData(-1, true)]
    [InlineData(-2, false)]
    public void A_due_date_may_be_at_most_one_day_before_utc_today(int daysFromToday, bool acceptable)
    {
        DueDatePolicy.IsAcceptable(TodayUtc.AddDays(daysFromToday), TodayUtc).ShouldBe(acceptable);
    }
}
