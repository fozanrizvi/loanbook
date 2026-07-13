using System.Net;
using System.Net.Http.Json;
using Loanbook.Api.Domain;
using Loanbook.Api.Features.Facilities;
using Microsoft.AspNetCore.Mvc;

namespace Loanbook.Api.Tests.Integration;

[Collection("api")]
public sealed class ScheduleEndpointTests(PostgresApiFixture fixture) : IAsyncLifetime
{
    private readonly HttpClient _client = fixture.Client;

    public Task InitializeAsync() => fixture.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Get_FixedBullet_MatchesDirectGeneratorOutput()
    {
        var facility = await _client.CreateFacility();
        await _client.RecordEvent(facility.Id, FacilityEventType.Draw, TestData.Origination, 600_000m);

        var schedule = (await _client.GetFromJsonAsync<List<SchedulePeriodResponse>>(
            $"/facilities/{facility.Id}/schedule", TestData.Json))!;

        var expected = ScheduleGenerator.Generate(
            new FacilityTerms(
                1_000_000m, new RateTerms.Fixed(0.085m), DayCountConvention.Act360,
                PaymentFrequency.Quarterly, AmortizationType.Bullet, TestData.Origination, TestData.Maturity),
            [new FacilityEvent(FacilityEventType.Draw, TestData.Origination, 600_000m)]);

        Assert.Equal(
            expected.Select(p => new SchedulePeriodResponse(
                p.Start, p.End, p.OpeningPrincipal, p.AnnualRate, p.Interest, p.ScheduledPrincipal, p.ClosingPrincipal)),
            schedule);
        Assert.Equal(0m, schedule[^1].ClosingPrincipal);
    }

    [Fact]
    public async Task Get_StraightLineWithMidLifePaydown_MatchesDirectGeneratorOutput()
    {
        var facility = await _client.CreateFacility(
            TestData.FixedTerms(amortization: AmortizationType.StraightLine));
        await _client.RecordEvent(facility.Id, FacilityEventType.Draw, TestData.Origination, 900_000m);
        await _client.RecordEvent(facility.Id, FacilityEventType.Paydown, new DateOnly(2026, 8, 1), 100_000m);

        var schedule = (await _client.GetFromJsonAsync<List<SchedulePeriodResponse>>(
            $"/facilities/{facility.Id}/schedule", TestData.Json))!;

        var expected = ScheduleGenerator.Generate(
            new FacilityTerms(
                1_000_000m, new RateTerms.Fixed(0.085m), DayCountConvention.Act360,
                PaymentFrequency.Quarterly, AmortizationType.StraightLine, TestData.Origination, TestData.Maturity),
            [
                new FacilityEvent(FacilityEventType.Draw, TestData.Origination, 900_000m),
                new FacilityEvent(FacilityEventType.Paydown, new DateOnly(2026, 8, 1), 100_000m),
            ]);

        Assert.Equal(expected.Count, schedule.Count);
        Assert.Equal(
            expected.Select(p => (p.Start, p.End, p.OpeningPrincipal, p.Interest, p.ScheduledPrincipal, p.ClosingPrincipal)),
            schedule.Select(p => (p.Start, p.End, p.OpeningPrincipal, p.Interest, p.ScheduledPrincipal, p.ClosingPrincipal)));
        Assert.Equal(0m, schedule[^1].ClosingPrincipal);
    }

    [Fact]
    public async Task Get_FloatingFacility_Returns422()
    {
        var facility = await _client.CreateFacility(TestData.FloatingTerms());

        var response = await _client.GetAsync($"/facilities/{facility.Id}/schedule");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var problem = (await response.Content.ReadFromJsonAsync<ProblemDetails>(TestData.Json))!;
        Assert.Contains("floating", problem.Title, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Get_UnknownFacility_Returns404()
    {
        var response = await _client.GetAsync($"/facilities/{Guid.NewGuid()}/schedule");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Get_FacilityWithoutEvents_ReturnsAllZeroPeriods()
    {
        var facility = await _client.CreateFacility();

        var schedule = (await _client.GetFromJsonAsync<List<SchedulePeriodResponse>>(
            $"/facilities/{facility.Id}/schedule", TestData.Json))!;

        Assert.NotEmpty(schedule);
        Assert.All(schedule, p =>
        {
            Assert.Equal(0m, p.OpeningPrincipal);
            Assert.Equal(0m, p.Interest);
            Assert.Equal(0m, p.ScheduledPrincipal);
            Assert.Equal(0m, p.ClosingPrincipal);
        });
    }
}
