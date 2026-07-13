using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Loanbook.Api.Domain;
using Loanbook.Api.Features.Facilities;

namespace Loanbook.Api.Tests.Integration;

internal static class TestData
{
    /// <summary>Mirrors the app's wire format: web defaults + camelCase string enums.</summary>
    public static readonly JsonSerializerOptions Json = new(JsonSerializerOptions.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public static readonly DateOnly Origination = new(2026, 1, 15);
    public static readonly DateOnly Maturity = new(2028, 1, 15);

    public static FacilityTermsRequest FixedTerms(
        decimal commitment = 1_000_000m,
        decimal annualRate = 0.085m,
        AmortizationType amortization = AmortizationType.Bullet,
        DateOnly? origination = null,
        DateOnly? maturity = null) =>
        new(
            commitment,
            new FixedRateDto(annualRate),
            DayCountConvention.Act360,
            PaymentFrequency.Quarterly,
            amortization,
            origination ?? Origination,
            maturity ?? Maturity);

    public static FacilityTermsRequest FloatingTerms(
        string benchmarkIndex = "SOFR",
        decimal spreadBps = 250m) =>
        FixedTerms() with { Rate = new FloatingRateDto(benchmarkIndex, spreadBps) };

    public static async Task<FacilityResponse> CreateFacility(
        this HttpClient client, FacilityTermsRequest? terms = null)
    {
        var response = await client.PostAsJsonAsync("/facilities", terms ?? FixedTerms(), Json);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<FacilityResponse>(Json))!;
    }

    public static async Task<FacilityEventResponse> RecordEvent(
        this HttpClient client, Guid facilityId, FacilityEventType type, DateOnly date, decimal amount)
    {
        var response = await client.PostAsJsonAsync(
            $"/facilities/{facilityId}/events", new RecordEventRequest(type, date, amount), Json);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<FacilityEventResponse>(Json))!;
    }
}
