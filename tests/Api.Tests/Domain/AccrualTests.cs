using Loanbook.Api.Domain;

namespace Loanbook.Api.Tests.Domain;

public class AccrualTests
{
    [Fact]
    public void Interest_act360_hand_computed()
    {
        // 1,000,000 * 8% * 90/360 = 20,000 exactly (2026-01-15 -> 2026-04-15 is 90 days)
        var interest = Accrual.Interest(
            1_000_000m, 0.08m, new DateOnly(2026, 1, 15), new DateOnly(2026, 4, 15), DayCountConvention.Act360);

        Assert.Equal(20_000m, interest);
    }

    [Fact]
    public void Interest_act360_non_terminating_fraction_rounds_at_period()
    {
        // 1,000,000 * 10.825% * 31/360 = 9,321.527777... -> 9,321.53 after period rounding
        var interest = Accrual.Interest(
            1_000_000m, 0.10825m, new DateOnly(2026, 1, 1), new DateOnly(2026, 2, 1), DayCountConvention.Act360);

        Assert.Equal(9_321.53m, Accrual.RoundMoney(interest));
    }

    [Fact]
    public void Interest_on_zero_principal_is_zero() =>
        Assert.Equal(0m, Accrual.Interest(
            0m, 0.08m, new DateOnly(2026, 1, 1), new DateOnly(2026, 2, 1), DayCountConvention.Act360));

    [Fact]
    public void Interest_rejects_negative_principal() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Accrual.Interest(
            -1m, 0.08m, new DateOnly(2026, 1, 1), new DateOnly(2026, 2, 1), DayCountConvention.Act360));

    [Theory]
    [InlineData("2.345", "2.34")] // half-even: 4 is even, stays
    [InlineData("2.355", "2.36")] // half-even: 5 rounds to even 6
    [InlineData("2.125", "2.12")]
    [InlineData("-2.345", "-2.34")]
    [InlineData("2.3449", "2.34")]
    public void RoundMoney_uses_bankers_rounding(string input, string expected) =>
        Assert.Equal(decimal.Parse(expected), Accrual.RoundMoney(decimal.Parse(input)));
}
