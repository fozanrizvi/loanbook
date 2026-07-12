namespace Loanbook.Api.Domain;

public abstract record RateTerms
{
    private RateTerms() { }

    /// <summary>Fixed annual rate as a decimal fraction (0.085m = 8.5%).</summary>
    public sealed record Fixed(decimal AnnualRate) : RateTerms;

    /// <summary>
    /// Term-rate floater: the benchmark is fixed once per interest period, at period start
    /// (term SOFR semantics — not daily-compounded overnight rates).
    /// </summary>
    public sealed record Floating(string BenchmarkIndex, decimal SpreadBps) : RateTerms;
}

public sealed class MissingFixingException(string index, DateOnly date)
    : Exception($"No {index} fixing on or before {date:O}; seed the benchmark curve back to the first accrual date.")
{
    public string Index { get; } = index;
    public DateOnly Date { get; } = date;
}

/// <summary>Fixings for one benchmark index; lookups resolve the most recent fixing on or before a date.</summary>
public sealed class BenchmarkCurve
{
    private readonly DateOnly[] _dates;
    private readonly decimal[] _rates;

    public string Index { get; }

    public BenchmarkCurve(string index, IEnumerable<(DateOnly EffectiveDate, decimal Rate)> fixings)
    {
        Index = index;
        var ordered = fixings.OrderBy(f => f.EffectiveDate).ToArray();
        var duplicate = ordered.GroupBy(f => f.EffectiveDate).FirstOrDefault(g => g.Count() > 1);
        if (duplicate is not null)
            throw new ArgumentException($"Duplicate {index} fixing for {duplicate.Key:O}", nameof(fixings));

        _dates = ordered.Select(f => f.EffectiveDate).ToArray();
        _rates = ordered.Select(f => f.Rate).ToArray();
    }

    public decimal RateOn(DateOnly date)
    {
        var i = Array.BinarySearch(_dates, date);
        if (i < 0)
            i = ~i - 1; // index of last fixing before `date`
        return i >= 0 ? _rates[i] : throw new MissingFixingException(Index, date);
    }
}
