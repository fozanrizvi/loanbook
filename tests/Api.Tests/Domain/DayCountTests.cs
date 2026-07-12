using Loanbook.Api.Domain;

namespace Loanbook.Api.Tests.Domain;

public class DayCountTests
{
    // Expected day counts verified by hand; year fraction = days / denominator.
    public static TheoryData<string, string, DayCountConvention, decimal> Cases => new()
    {
        // ACT/360 — actual calendar days
        { "2026-01-15", "2026-04-15", DayCountConvention.Act360, 90m / 360m },   // 16+28+31+15
        { "2026-04-15", "2026-07-15", DayCountConvention.Act360, 91m / 360m },   // 15+31+30+15
        { "2024-02-28", "2024-03-01", DayCountConvention.Act360, 2m / 360m },    // leap: includes Feb 29
        { "2023-02-28", "2023-03-01", DayCountConvention.Act360, 1m / 360m },    // non-leap
        { "2026-03-01", "2026-03-01", DayCountConvention.Act360, 0m },           // empty period

        // ACT/365F — actual days over fixed 365, even across leap years
        { "2024-01-01", "2025-01-01", DayCountConvention.Act365F, 366m / 365m },
        { "2025-01-01", "2026-01-01", DayCountConvention.Act365F, 365m / 365m },

        // 30/360 US (NASD): d1=31 -> 30; d2=31 -> 30 only when adjusted d1 is 30
        { "2026-01-15", "2026-02-15", DayCountConvention.Thirty360Us, 30m / 360m },
        { "2026-01-31", "2026-02-28", DayCountConvention.Thirty360Us, 28m / 360m },  // 30*1 + (28-30)
        { "2026-01-30", "2026-03-31", DayCountConvention.Thirty360Us, 60m / 360m },  // d2 31->30
        { "2026-01-31", "2026-03-31", DayCountConvention.Thirty360Us, 60m / 360m },  // both adjusted
        { "2026-01-15", "2026-03-31", DayCountConvention.Thirty360Us, 76m / 360m },  // d2 stays 31: 30*2 + (31-15)
        { "2024-02-28", "2024-03-01", DayCountConvention.Thirty360Us, 3m / 360m },   // no Feb EOM adjustment
        { "2026-01-15", "2027-01-15", DayCountConvention.Thirty360Us, 360m / 360m },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void YearFraction_matches_hand_computed_values(
        string start, string end, DayCountConvention convention, decimal expected)
    {
        var actual = DayCount.YearFraction(DateOnly.Parse(start), DateOnly.Parse(end), convention);

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void YearFraction_rejects_end_before_start()
    {
        var ex = Assert.Throws<ArgumentException>(() =>
            DayCount.YearFraction(new DateOnly(2026, 2, 1), new DateOnly(2026, 1, 1), DayCountConvention.Act360));

        Assert.Contains("must not precede", ex.Message);
    }
}
