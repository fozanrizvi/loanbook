using System.Net;
using System.Net.Http.Json;
using Loanbook.Api.Domain;
using Loanbook.Api.Features.Facilities;
using Microsoft.AspNetCore.Mvc;

namespace Loanbook.Api.Tests.Integration;

[Collection("api")]
public sealed class FacilityEventTests(PostgresApiFixture fixture) : IAsyncLifetime
{
    private readonly HttpClient _client = fixture.Client;

    public Task InitializeAsync() => fixture.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Post_Draw_Returns201_AndListIsOrderedByDate()
    {
        var facility = await _client.CreateFacility();

        // Recorded out of chronological order on purpose; the list must sort by date.
        var later = await _client.RecordEvent(facility.Id, FacilityEventType.Draw, new DateOnly(2026, 6, 1), 100_000m);
        var earlier = await _client.RecordEvent(facility.Id, FacilityEventType.Draw, TestData.Origination, 500_000m);

        var events = (await _client.GetFromJsonAsync<List<FacilityEventResponse>>(
            $"/facilities/{facility.Id}/events", TestData.Json))!;

        Assert.Equal([earlier.Id, later.Id], events.Select(e => e.Id));
        Assert.Equal(FacilityEventType.Draw, events[0].Type);
        Assert.Equal(500_000m, events[0].Amount);
    }

    [Fact]
    public async Task Post_DrawExceedingCommitment_Returns409()
    {
        var facility = await _client.CreateFacility();
        await _client.RecordEvent(facility.Id, FacilityEventType.Draw, TestData.Origination, 800_000m);

        var response = await _client.PostAsJsonAsync(
            $"/facilities/{facility.Id}/events",
            new RecordEventRequest(FacilityEventType.Draw, new DateOnly(2026, 3, 1), 300_000m),
            TestData.Json);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = (await response.Content.ReadFromJsonAsync<ProblemDetails>(TestData.Json))!;
        Assert.Contains("exceeds commitment", problem.Detail);
    }

    [Fact]
    public async Task Post_PaydownExceedingBalance_Returns409()
    {
        var facility = await _client.CreateFacility();
        await _client.RecordEvent(facility.Id, FacilityEventType.Draw, TestData.Origination, 600_000m);

        var response = await _client.PostAsJsonAsync(
            $"/facilities/{facility.Id}/events",
            new RecordEventRequest(FacilityEventType.Paydown, new DateOnly(2026, 3, 1), 700_000m),
            TestData.Json);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = (await response.Content.ReadFromJsonAsync<ProblemDetails>(TestData.Json))!;
        Assert.Contains("exceeds outstanding balance", problem.Detail);
    }

    [Fact]
    public async Task Post_NonPositiveAmount_Returns400WithFieldError()
    {
        var facility = await _client.CreateFacility();

        var response = await _client.PostAsJsonAsync(
            $"/facilities/{facility.Id}/events",
            new RecordEventRequest(FacilityEventType.Draw, TestData.Origination, 0m),
            TestData.Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(TestData.Json))!;
        Assert.Contains("amount", problem.Errors.Keys);
    }

    [Theory]
    [InlineData(2026, 1, 14)] // day before origination
    [InlineData(2028, 1, 15)] // on maturity (window is exclusive)
    public async Task Post_EventOutsideFacilityWindow_Returns400(int year, int month, int day)
    {
        var facility = await _client.CreateFacility();

        var response = await _client.PostAsJsonAsync(
            $"/facilities/{facility.Id}/events",
            new RecordEventRequest(FacilityEventType.Draw, new DateOnly(year, month, day), 100_000m),
            TestData.Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(TestData.Json))!;
        Assert.Contains("date", problem.Errors.Keys);
    }

    [Fact]
    public async Task Post_ToUnknownFacility_Returns404()
    {
        var response = await _client.PostAsJsonAsync(
            $"/facilities/{Guid.NewGuid()}/events",
            new RecordEventRequest(FacilityEventType.Draw, TestData.Origination, 100_000m),
            TestData.Json);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
