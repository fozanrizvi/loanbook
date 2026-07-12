namespace Loanbook.Api.Domain;

public enum PaymentFrequency
{
    Monthly,
    Quarterly,
}

public enum AmortizationType
{
    Bullet,
    StraightLine,
}

public sealed record FacilityTerms(
    decimal Commitment,
    RateTerms Rate,
    DayCountConvention DayCount,
    PaymentFrequency PaymentFrequency,
    AmortizationType Amortization,
    DateOnly OriginationDate,
    DateOnly MaturityDate);

public enum FacilityEventType
{
    Draw,
    Paydown,
}

/// <summary>An economic fact. Effective from its date: a draw accrues from, and a paydown stops accruing on, <see cref="Date"/>.</summary>
public sealed record FacilityEvent(FacilityEventType Type, DateOnly Date, decimal Amount);

/// <summary>One interest period. Accrual runs [<see cref="Start"/>, <see cref="End"/>); payment falls on <see cref="End"/>.</summary>
public sealed record SchedulePeriod(
    DateOnly Start,
    DateOnly End,
    decimal OpeningPrincipal,
    decimal AnnualRate,
    decimal Interest,
    decimal ScheduledPrincipal,
    decimal ClosingPrincipal);

public static class ScheduleGenerator
{
    /// <summary>
    /// Builds the payment schedule from terms + economic events. Straight-line amortization is
    /// level principal over remaining periods, recomputed each period so draws and voluntary
    /// paydowns re-level the remaining payments; the final period always repays the balance.
    /// </summary>
    public static IReadOnlyList<SchedulePeriod> Generate(
        FacilityTerms terms,
        IReadOnlyList<FacilityEvent> events,
        BenchmarkCurve? curve = null)
    {
        Validate(terms, events);

        var boundaries = PaymentDates(terms);
        var sortedEvents = events.OrderBy(e => e.Date).ToList();
        var periods = new List<SchedulePeriod>(boundaries.Count - 1);

        decimal balance = 0m;
        var nextEvent = 0;

        // Events on the origination date establish the opening balance of the first period.
        nextEvent = ApplyEventsThrough(sortedEvents, nextEvent, terms.OriginationDate, terms, ref balance);

        for (var p = 0; p < boundaries.Count - 1; p++)
        {
            var start = boundaries[p];
            var end = boundaries[p + 1];
            var opening = balance;
            var rate = Accrual.ResolveAnnualRate(terms.Rate, start, curve);

            // Accrue over sub-spans of constant balance, splitting at event dates inside the period.
            decimal interest = 0m;
            var cursor = start;
            while (nextEvent < sortedEvents.Count && sortedEvents[nextEvent].Date < end)
            {
                var eventDate = sortedEvents[nextEvent].Date;
                interest += Accrual.Interest(balance, rate, cursor, eventDate, terms.DayCount);
                nextEvent = ApplyEventsThrough(sortedEvents, nextEvent, eventDate, terms, ref balance);
                cursor = eventDate;
            }

            interest += Accrual.Interest(balance, rate, cursor, end, terms.DayCount);

            var remainingPeriods = boundaries.Count - 1 - p;
            var scheduledPrincipal = terms.Amortization switch
            {
                _ when remainingPeriods == 1 => balance,
                AmortizationType.Bullet => 0m,
                AmortizationType.StraightLine => Accrual.RoundMoney(balance / remainingPeriods),
                _ => throw new ArgumentOutOfRangeException(nameof(terms), terms.Amortization, null),
            };

            balance -= scheduledPrincipal;
            periods.Add(new SchedulePeriod(
                start,
                end,
                opening,
                rate,
                Accrual.RoundMoney(interest),
                scheduledPrincipal,
                balance));
        }

        return periods;
    }

    /// <summary>Payment dates roll on the origination day-of-month (clamped to shorter months); a short final stub ends at maturity.</summary>
    private static List<DateOnly> PaymentDates(FacilityTerms terms)
    {
        var step = terms.PaymentFrequency == PaymentFrequency.Monthly ? 1 : 3;
        var dates = new List<DateOnly> { terms.OriginationDate };

        for (var i = 1; ; i++)
        {
            var next = terms.OriginationDate.AddMonths(step * i);
            if (next >= terms.MaturityDate)
            {
                dates.Add(terms.MaturityDate);
                return dates;
            }

            dates.Add(next);
        }
    }

    private static int ApplyEventsThrough(
        List<FacilityEvent> events,
        int index,
        DateOnly date,
        FacilityTerms terms,
        ref decimal balance)
    {
        while (index < events.Count && events[index].Date <= date)
        {
            var e = events[index];
            balance = e.Type switch
            {
                FacilityEventType.Draw when balance + e.Amount > terms.Commitment =>
                    throw new InvalidOperationException(
                        $"Draw of {e.Amount} on {e.Date:O} exceeds commitment {terms.Commitment} (balance {balance})"),
                FacilityEventType.Draw => balance + e.Amount,
                FacilityEventType.Paydown when e.Amount > balance =>
                    throw new InvalidOperationException(
                        $"Paydown of {e.Amount} on {e.Date:O} exceeds outstanding balance {balance}"),
                FacilityEventType.Paydown => balance - e.Amount,
                _ => throw new ArgumentOutOfRangeException(nameof(events), e.Type, null),
            };
            index++;
        }

        return index;
    }

    private static void Validate(FacilityTerms terms, IReadOnlyList<FacilityEvent> events)
    {
        if (terms.Commitment <= 0)
            throw new ArgumentException($"Commitment must be positive, was {terms.Commitment}", nameof(terms));
        if (terms.MaturityDate <= terms.OriginationDate)
            throw new ArgumentException(
                $"Maturity {terms.MaturityDate:O} must follow origination {terms.OriginationDate:O}", nameof(terms));

        foreach (var e in events)
        {
            if (e.Amount <= 0)
                throw new ArgumentException($"{e.Type} on {e.Date:O} must have a positive amount, was {e.Amount}", nameof(events));
            if (e.Date < terms.OriginationDate || e.Date >= terms.MaturityDate)
                throw new ArgumentException(
                    $"{e.Type} on {e.Date:O} falls outside [{terms.OriginationDate:O}, {terms.MaturityDate:O})", nameof(events));
        }
    }
}
