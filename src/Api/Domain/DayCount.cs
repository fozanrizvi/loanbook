namespace Loanbook.Api.Domain;

public enum DayCountConvention
{
    Act360,
    Thirty360Us,
    Act365F,
}

public static class DayCount
{
    /// <summary>
    /// Year fraction between <paramref name="start"/> (inclusive) and <paramref name="end"/>
    /// (exclusive) under the given convention. 30/360 US follows the NASD rule without the
    /// end-of-February EOM adjustment.
    /// </summary>
    public static decimal YearFraction(DateOnly start, DateOnly end, DayCountConvention convention)
    {
        if (end < start)
            throw new ArgumentException($"end ({end:O}) must not precede start ({start:O})", nameof(end));

        return convention switch
        {
            DayCountConvention.Act360 => ActualDays(start, end) / 360m,
            DayCountConvention.Act365F => ActualDays(start, end) / 365m,
            DayCountConvention.Thirty360Us => Thirty360UsDays(start, end) / 360m,
            _ => throw new ArgumentOutOfRangeException(nameof(convention), convention, null),
        };
    }

    private static decimal ActualDays(DateOnly start, DateOnly end) =>
        end.DayNumber - start.DayNumber;

    private static decimal Thirty360UsDays(DateOnly start, DateOnly end)
    {
        var d1 = start.Day;
        var d2 = end.Day;

        if (d1 == 31)
            d1 = 30;
        if (d2 == 31 && d1 == 30)
            d2 = 30;

        return 360 * (end.Year - start.Year) + 30 * (end.Month - start.Month) + (d2 - d1);
    }
}
