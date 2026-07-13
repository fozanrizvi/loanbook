using Loanbook.Api.Domain;

namespace Loanbook.Api.Infrastructure;

public enum RateType
{
    Fixed,
    Floating,
}

/// <summary>
/// Persistence shape of a facility: terms flattened to columns with a rate-type
/// discriminator so the pure domain records stay EF-free.
/// </summary>
public sealed class FacilityEntity
{
    public Guid Id { get; set; }
    public decimal Commitment { get; set; }
    public RateType RateType { get; set; }
    public decimal? FixedAnnualRate { get; set; }
    public string? FloatingBenchmarkIndex { get; set; }
    public decimal? FloatingSpreadBps { get; set; }
    public DayCountConvention DayCount { get; set; }
    public PaymentFrequency PaymentFrequency { get; set; }
    public AmortizationType Amortization { get; set; }
    public DateOnly OriginationDate { get; set; }
    public DateOnly MaturityDate { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public List<FacilityEventEntity> Events { get; } = [];

    public FacilityTerms ToTerms() =>
        new(
            Commitment,
            RateType switch
            {
                RateType.Fixed => new RateTerms.Fixed(FixedAnnualRate!.Value),
                RateType.Floating => new RateTerms.Floating(FloatingBenchmarkIndex!, FloatingSpreadBps!.Value),
                _ => throw new ArgumentOutOfRangeException(nameof(RateType), RateType, null),
            },
            DayCount,
            PaymentFrequency,
            Amortization,
            OriginationDate,
            MaturityDate);

    public void ApplyTerms(FacilityTerms terms)
    {
        Commitment = terms.Commitment;
        (RateType, FixedAnnualRate, FloatingBenchmarkIndex, FloatingSpreadBps) = terms.Rate switch
        {
            RateTerms.Fixed f => (RateType.Fixed, (decimal?)f.AnnualRate, (string?)null, (decimal?)null),
            RateTerms.Floating fl => (RateType.Floating, null, fl.BenchmarkIndex, fl.SpreadBps),
            _ => throw new ArgumentOutOfRangeException(nameof(terms), terms.Rate, null),
        };
        DayCount = terms.DayCount;
        PaymentFrequency = terms.PaymentFrequency;
        Amortization = terms.Amortization;
        OriginationDate = terms.OriginationDate;
        MaturityDate = terms.MaturityDate;
    }
}
