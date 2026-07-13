using Loanbook.Api.Domain;
using Loanbook.Api.Infrastructure;

namespace Loanbook.Api.Features.Facilities;

public static class FacilityMapping
{
    public static FacilityTerms ToDomain(this FacilityTermsRequest request) =>
        new(
            request.Commitment,
            request.Rate.ToDomain(),
            request.DayCount,
            request.PaymentFrequency,
            request.Amortization,
            request.OriginationDate,
            request.MaturityDate);

    public static RateTerms ToDomain(this RateTermsDto dto) =>
        dto switch
        {
            FixedRateDto f => new RateTerms.Fixed(f.AnnualRate),
            FloatingRateDto fl => new RateTerms.Floating(fl.BenchmarkIndex, fl.SpreadBps),
            _ => throw new ArgumentOutOfRangeException(nameof(dto), dto, null),
        };

    public static RateTermsDto ToDto(this RateTerms rate) =>
        rate switch
        {
            RateTerms.Fixed f => new FixedRateDto(f.AnnualRate),
            RateTerms.Floating fl => new FloatingRateDto(fl.BenchmarkIndex, fl.SpreadBps),
            _ => throw new ArgumentOutOfRangeException(nameof(rate), rate, null),
        };

    public static FacilityEvent ToDomain(this RecordEventRequest request) =>
        new(request.Type, request.Date, request.Amount);

    public static FacilityResponse ToResponse(this FacilityEntity entity) =>
        new(
            entity.Id,
            entity.Commitment,
            entity.ToTerms().Rate.ToDto(),
            entity.DayCount,
            entity.PaymentFrequency,
            entity.Amortization,
            entity.OriginationDate,
            entity.MaturityDate,
            entity.CreatedAt,
            entity.UpdatedAt);

    public static FacilityEventResponse ToResponse(this FacilityEventEntity entity) =>
        new(entity.Id, entity.Type, entity.Date, entity.Amount);

    public static SchedulePeriodResponse ToResponse(this SchedulePeriod period) =>
        new(
            period.Start,
            period.End,
            period.OpeningPrincipal,
            period.AnnualRate,
            period.Interest,
            period.ScheduledPrincipal,
            period.ClosingPrincipal);
}
