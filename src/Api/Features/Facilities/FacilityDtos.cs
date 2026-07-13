using System.Text.Json.Serialization;
using Loanbook.Api.Domain;

namespace Loanbook.Api.Features.Facilities;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(FixedRateDto), "fixed")]
[JsonDerivedType(typeof(FloatingRateDto), "floating")]
public abstract record RateTermsDto;

public sealed record FixedRateDto(decimal AnnualRate) : RateTermsDto;

public sealed record FloatingRateDto(string BenchmarkIndex, decimal SpreadBps) : RateTermsDto;

public sealed record FacilityTermsRequest(
    decimal Commitment,
    RateTermsDto Rate,
    DayCountConvention DayCount,
    PaymentFrequency PaymentFrequency,
    AmortizationType Amortization,
    DateOnly OriginationDate,
    DateOnly MaturityDate);

public sealed record RecordEventRequest(FacilityEventType Type, DateOnly Date, decimal Amount);

public sealed record FacilityResponse(
    Guid Id,
    decimal Commitment,
    RateTermsDto Rate,
    DayCountConvention DayCount,
    PaymentFrequency PaymentFrequency,
    AmortizationType Amortization,
    DateOnly OriginationDate,
    DateOnly MaturityDate,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record FacilityEventResponse(Guid Id, FacilityEventType Type, DateOnly Date, decimal Amount);

public sealed record SchedulePeriodResponse(
    DateOnly Start,
    DateOnly End,
    decimal OpeningPrincipal,
    decimal AnnualRate,
    decimal Interest,
    decimal ScheduledPrincipal,
    decimal ClosingPrincipal);
