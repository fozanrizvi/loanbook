using System.Net;
using System.Net.Http.Json;
using System.Text;
using Loanbook.Api.Domain;
using Loanbook.Api.Features.Facilities;
using Microsoft.AspNetCore.Mvc;

namespace Loanbook.Api.Tests.Integration;

[Collection("api")]
public sealed class FacilityCrudTests(PostgresApiFixture fixture) : IAsyncLifetime
{
    private readonly HttpClient _client = fixture.Client;

    public Task InitializeAsync() => fixture.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Post_FixedFacility_Returns201_AndRoundTripsTerms()
    {
        var response = await _client.PostAsJsonAsync("/facilities", TestData.FixedTerms(), TestData.Json);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<FacilityResponse>(TestData.Json))!;
        Assert.Equal($"/facilities/{body.Id}", response.Headers.Location!.ToString());
        Assert.Equal(1_000_000m, body.Commitment);
        var rate = Assert.IsType<FixedRateDto>(body.Rate);
        Assert.Equal(0.085m, rate.AnnualRate);
        Assert.Equal(DayCountConvention.Act360, body.DayCount);
        Assert.Equal(TestData.Origination, body.OriginationDate);
        Assert.Equal(TestData.Maturity, body.MaturityDate);
    }

    [Fact]
    public async Task Post_FloatingFacility_RoundTripsRate()
    {
        var response = await _client.PostAsJsonAsync("/facilities", TestData.FloatingTerms(), TestData.Json);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<FacilityResponse>(TestData.Json))!;
        var rate = Assert.IsType<FloatingRateDto>(body.Rate);
        Assert.Equal("SOFR", rate.BenchmarkIndex);
        Assert.Equal(250m, rate.SpreadBps);
    }

    [Fact]
    public async Task Post_NonPositiveCommitment_Returns400WithFieldError()
    {
        var response = await _client.PostAsJsonAsync(
            "/facilities", TestData.FixedTerms(commitment: 0m), TestData.Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(TestData.Json))!;
        Assert.Contains("commitment", problem.Errors.Keys);
    }

    [Fact]
    public async Task Post_MaturityNotAfterOrigination_Returns400()
    {
        var terms = TestData.FixedTerms(origination: new DateOnly(2027, 1, 1), maturity: new DateOnly(2026, 1, 1));
        var response = await _client.PostAsJsonAsync("/facilities", terms, TestData.Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(TestData.Json))!;
        Assert.Contains("maturityDate", problem.Errors.Keys);
    }

    [Fact]
    public async Task Post_UnknownRateTypeDiscriminator_Returns400()
    {
        const string json = """
            {"commitment":1000000,"rate":{"type":"stepped","annualRate":0.08},"dayCount":"act360",
             "paymentFrequency":"quarterly","amortization":"bullet",
             "originationDate":"2026-01-15","maturityDate":"2028-01-15"}
            """;
        var response = await _client.PostAsync(
            "/facilities", new StringContent(json, Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Post_InvalidEnumValue_Returns400()
    {
        const string json = """
            {"commitment":1000000,"rate":{"type":"fixed","annualRate":0.08},"dayCount":"act364",
             "paymentFrequency":"quarterly","amortization":"bullet",
             "originationDate":"2026-01-15","maturityDate":"2028-01-15"}
            """;
        var response = await _client.PostAsync(
            "/facilities", new StringContent(json, Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Get_List_ReturnsCreatedFacilities_AndPaginates()
    {
        var first = await _client.CreateFacility();
        var second = await _client.CreateFacility(TestData.FloatingTerms());

        var all = (await _client.GetFromJsonAsync<List<FacilityResponse>>("/facilities", TestData.Json))!;
        Assert.Equal([first.Id, second.Id], all.Select(f => f.Id));

        var pageOne = (await _client.GetFromJsonAsync<List<FacilityResponse>>(
            "/facilities?page=1&pageSize=1", TestData.Json))!;
        var pageTwo = (await _client.GetFromJsonAsync<List<FacilityResponse>>(
            "/facilities?page=2&pageSize=1", TestData.Json))!;
        Assert.Equal(first.Id, Assert.Single(pageOne).Id);
        Assert.Equal(second.Id, Assert.Single(pageTwo).Id);
    }

    [Fact]
    public async Task Get_ById_ReturnsFacility_AndUnknownIdReturns404()
    {
        var created = await _client.CreateFacility();

        var found = (await _client.GetFromJsonAsync<FacilityResponse>(
            $"/facilities/{created.Id}", TestData.Json))!;
        // Postgres stores timestamps at microsecond precision, so ticks differ from the
        // in-memory values the POST response carried; compare those with a tolerance.
        Assert.Equal(created with { CreatedAt = found.CreatedAt, UpdatedAt = found.UpdatedAt }, found);
        Assert.True(Math.Abs((found.CreatedAt - created.CreatedAt).TotalMilliseconds) < 1);

        var missing = await _client.GetAsync($"/facilities/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task Put_WithoutEvents_ReplacesTerms_AndBumpsUpdatedAt()
    {
        var created = await _client.CreateFacility();

        var response = await _client.PutAsJsonAsync(
            $"/facilities/{created.Id}",
            TestData.FixedTerms(commitment: 2_000_000m, annualRate: 0.09m),
            TestData.Json);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = (await response.Content.ReadFromJsonAsync<FacilityResponse>(TestData.Json))!;
        Assert.Equal(2_000_000m, updated.Commitment);
        Assert.Equal(0.09m, Assert.IsType<FixedRateDto>(updated.Rate).AnnualRate);
        Assert.True(updated.UpdatedAt > created.UpdatedAt);

        var fetched = (await _client.GetFromJsonAsync<FacilityResponse>(
            $"/facilities/{created.Id}", TestData.Json))!;
        Assert.Equal(2_000_000m, fetched.Commitment);
    }

    [Fact]
    public async Task Put_UnknownFacility_Returns404()
    {
        var response = await _client.PutAsJsonAsync(
            $"/facilities/{Guid.NewGuid()}", TestData.FixedTerms(), TestData.Json);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Put_CommitmentBelowExistingDraw_Returns409()
    {
        var created = await _client.CreateFacility();
        await _client.RecordEvent(created.Id, FacilityEventType.Draw, TestData.Origination, 600_000m);

        var response = await _client.PutAsJsonAsync(
            $"/facilities/{created.Id}", TestData.FixedTerms(commitment: 500_000m), TestData.Json);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = (await response.Content.ReadFromJsonAsync<ProblemDetails>(TestData.Json))!;
        Assert.Contains("commitment", problem.Detail, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Put_WindowExcludingExistingEvent_Returns409()
    {
        var created = await _client.CreateFacility();
        await _client.RecordEvent(created.Id, FacilityEventType.Draw, new DateOnly(2026, 2, 1), 100_000m);

        var narrowed = TestData.FixedTerms(origination: new DateOnly(2026, 3, 1));
        var response = await _client.PutAsJsonAsync($"/facilities/{created.Id}", narrowed, TestData.Json);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Delete_Returns204_ThenGet404_AndUnknownDelete404()
    {
        var created = await _client.CreateFacility();

        var deleted = await _client.DeleteAsync($"/facilities/{created.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        var fetch = await _client.GetAsync($"/facilities/{created.Id}");
        Assert.Equal(HttpStatusCode.NotFound, fetch.StatusCode);

        var again = await _client.DeleteAsync($"/facilities/{created.Id}");
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
    }

    [Fact]
    public async Task Delete_FacilityWithEvents_CascadesToEvents()
    {
        var created = await _client.CreateFacility();
        await _client.RecordEvent(created.Id, FacilityEventType.Draw, TestData.Origination, 100_000m);

        var deleted = await _client.DeleteAsync($"/facilities/{created.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        var events = await _client.GetAsync($"/facilities/{created.Id}/events");
        Assert.Equal(HttpStatusCode.NotFound, events.StatusCode);
    }
}
