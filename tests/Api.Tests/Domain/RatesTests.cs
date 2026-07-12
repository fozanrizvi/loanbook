using Loanbook.Api.Domain;

namespace Loanbook.Api.Tests.Domain;

public class RatesTests
{
    private static BenchmarkCurve Sofr() => new("SOFR",
    [
        (new DateOnly(2026, 1, 2), 0.0530m),
        (new DateOnly(2026, 2, 2), 0.0525m),
        (new DateOnly(2026, 3, 2), 0.0510m),
    ]);

    [Fact]
    public void RateOn_exact_fixing_date_returns_that_fixing() =>
        Assert.Equal(0.0525m, Sofr().RateOn(new DateOnly(2026, 2, 2)));

    [Fact]
    public void RateOn_between_fixings_returns_most_recent_prior() =>
        Assert.Equal(0.0530m, Sofr().RateOn(new DateOnly(2026, 2, 1)));

    [Fact]
    public void RateOn_after_last_fixing_returns_last() =>
        Assert.Equal(0.0510m, Sofr().RateOn(new DateOnly(2026, 12, 31)));

    [Fact]
    public void RateOn_before_first_fixing_throws()
    {
        var ex = Assert.Throws<MissingFixingException>(() => Sofr().RateOn(new DateOnly(2026, 1, 1)));

        Assert.Equal("SOFR", ex.Index);
        Assert.Equal(new DateOnly(2026, 1, 1), ex.Date);
    }

    [Fact]
    public void Curve_rejects_duplicate_fixing_dates() =>
        Assert.Throws<ArgumentException>(() => new BenchmarkCurve("SOFR",
        [
            (new DateOnly(2026, 1, 2), 0.0530m),
            (new DateOnly(2026, 1, 2), 0.0531m),
        ]));

    [Fact]
    public void ResolveAnnualRate_fixed_ignores_curve() =>
        Assert.Equal(0.085m, Accrual.ResolveAnnualRate(new RateTerms.Fixed(0.085m), new DateOnly(2026, 1, 1)));

    [Fact]
    public void ResolveAnnualRate_floating_adds_spread_to_period_start_fixing()
    {
        // Fixing 5.25% on 2026-02-02 + 550 bps spread
        var rate = Accrual.ResolveAnnualRate(
            new RateTerms.Floating("SOFR", SpreadBps: 550m), new DateOnly(2026, 2, 2), Sofr());

        Assert.Equal(0.1075m, rate);
    }

    [Fact]
    public void ResolveAnnualRate_floating_without_curve_throws() =>
        Assert.Throws<ArgumentNullException>(() =>
            Accrual.ResolveAnnualRate(new RateTerms.Floating("SOFR", 550m), new DateOnly(2026, 2, 2)));

    [Fact]
    public void ResolveAnnualRate_floating_with_mismatched_curve_throws()
    {
        var ex = Assert.Throws<ArgumentException>(() =>
            Accrual.ResolveAnnualRate(new RateTerms.Floating("EURIBOR", 550m), new DateOnly(2026, 2, 2), Sofr()));

        Assert.Contains("EURIBOR", ex.Message);
    }
}
