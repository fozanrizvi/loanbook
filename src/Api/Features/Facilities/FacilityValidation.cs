using Loanbook.Api.Domain;

namespace Loanbook.Api.Features.Facilities;

/// <summary>
/// Transport-level fail-fast checks producing ValidationProblem payloads.
/// Economic invariants (balance vs commitment, event replay) stay in the domain.
/// </summary>
public static class FacilityValidation
{
    public static Dictionary<string, string[]> Validate(FacilityTermsRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        if (request.Commitment <= 0)
            errors.AddError("commitment", "Commitment must be positive.");
        if (request.MaturityDate <= request.OriginationDate)
            errors.AddError("maturityDate", "Maturity date must be after the origination date.");

        switch (request.Rate)
        {
            case null:
                errors.AddError("rate", "Rate is required.");
                break;
            case FixedRateDto fixedRate when fixedRate.AnnualRate is <= 0 or >= 1:
                errors.AddError("rate.annualRate", "Annual rate must be a fraction between 0 and 1 exclusive (e.g. 0.085 for 8.5%).");
                break;
            case FloatingRateDto floating:
                if (string.IsNullOrWhiteSpace(floating.BenchmarkIndex) || floating.BenchmarkIndex.Length > 20)
                    errors.AddError("rate.benchmarkIndex", "Benchmark index is required and must be at most 20 characters.");
                if (floating.SpreadBps <= 0)
                    errors.AddError("rate.spreadBps", "Spread must be positive.");
                break;
        }

        return errors;
    }

    public static Dictionary<string, string[]> Validate(RecordEventRequest request, FacilityTerms terms)
    {
        var errors = new Dictionary<string, string[]>();

        if (request.Amount <= 0)
            errors.AddError("amount", "Amount must be positive.");
        if (request.Date < terms.OriginationDate || request.Date >= terms.MaturityDate)
            errors.AddError("date", $"Date must fall within [{terms.OriginationDate:O}, {terms.MaturityDate:O}).");

        return errors;
    }

    private static void AddError(this Dictionary<string, string[]> errors, string key, string message) =>
        errors[key] = errors.TryGetValue(key, out var existing) ? [.. existing, message] : [message];
}
