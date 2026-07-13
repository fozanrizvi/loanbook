namespace Loanbook.Api.Domain;

/// <summary>
/// Facility-level invariants shared by schedule generation and API-side revalidation
/// (e.g. changing terms on a facility that already has events).
/// </summary>
public static class FacilityInvariants
{
    /// <summary>
    /// Validates terms and replays events chronologically against them.
    /// Throws <see cref="ArgumentException"/> for malformed terms or events,
    /// <see cref="InvalidOperationException"/> for balance violations
    /// (draw over commitment, paydown over balance).
    /// </summary>
    public static void Check(FacilityTerms terms, IReadOnlyList<FacilityEvent> events)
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

        decimal balance = 0m;
        foreach (var e in events.OrderBy(e => e.Date))
            balance = Apply(terms, balance, e);
    }

    /// <summary>Applies one event to a running balance, enforcing commitment and balance limits.</summary>
    public static decimal Apply(FacilityTerms terms, decimal balance, FacilityEvent e) =>
        e.Type switch
        {
            FacilityEventType.Draw when balance + e.Amount > terms.Commitment =>
                throw new InvalidOperationException(
                    $"Draw of {e.Amount} on {e.Date:O} exceeds commitment {terms.Commitment} (balance {balance})"),
            FacilityEventType.Draw => balance + e.Amount,
            FacilityEventType.Paydown when e.Amount > balance =>
                throw new InvalidOperationException(
                    $"Paydown of {e.Amount} on {e.Date:O} exceeds outstanding balance {balance}"),
            FacilityEventType.Paydown => balance - e.Amount,
            _ => throw new ArgumentOutOfRangeException(nameof(e), e.Type, null),
        };
}
