namespace Loanbook.Api.Domain;

public static class Accrual
{
    /// <summary>
    /// Annual rate applying to an interest period starting at <paramref name="periodStart"/>.
    /// Floating terms resolve the benchmark fixing at period start (term-rate semantics).
    /// </summary>
    public static decimal ResolveAnnualRate(RateTerms terms, DateOnly periodStart, BenchmarkCurve? curve = null)
    {
        switch (terms)
        {
            case RateTerms.Fixed f:
                return f.AnnualRate;
            case RateTerms.Floating f:
                if (curve is null)
                    throw new ArgumentNullException(nameof(curve), $"Floating terms ({f.BenchmarkIndex}) require a benchmark curve");
                if (curve.Index != f.BenchmarkIndex)
                    throw new ArgumentException($"Curve is for {curve.Index}, terms reference {f.BenchmarkIndex}", nameof(curve));
                return curve.RateOn(periodStart) + f.SpreadBps / 10_000m;
            default:
                throw new ArgumentOutOfRangeException(nameof(terms), terms, null);
        }
    }

    /// <summary>
    /// Interest accrued on <paramref name="principal"/> from <paramref name="start"/> (inclusive)
    /// to <paramref name="end"/> (exclusive). Unrounded — callers round with <see cref="RoundMoney"/>
    /// once per period boundary, never per sub-span.
    /// </summary>
    public static decimal Interest(
        decimal principal,
        decimal annualRate,
        DateOnly start,
        DateOnly end,
        DayCountConvention convention)
    {
        if (principal < 0)
            throw new ArgumentOutOfRangeException(nameof(principal), principal, "Principal must not be negative");

        return principal * annualRate * DayCount.YearFraction(start, end, convention);
    }

    /// <summary>Money rounding policy: half-even (banker's) to 2 dp.</summary>
    public static decimal RoundMoney(decimal amount) => Math.Round(amount, 2, MidpointRounding.ToEven);
}
