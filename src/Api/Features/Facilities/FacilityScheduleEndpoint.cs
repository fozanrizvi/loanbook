using Loanbook.Api.Domain;
using Loanbook.Api.Infrastructure;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Loanbook.Api.Features.Facilities;

public static class FacilityScheduleEndpoint
{
    public static void Map(RouteGroupBuilder facilities) =>
        facilities.MapGet("/{id:guid}/schedule", Get);

    private static async Task<Results<Ok<List<SchedulePeriodResponse>>, NotFound, ProblemHttpResult>> Get(
        Guid id,
        LoanbookDbContext db,
        CancellationToken ct)
    {
        var entity = await db.Facilities
            .AsNoTracking()
            .Include(f => f.Events)
            .SingleOrDefaultAsync(f => f.Id == id, ct);
        if (entity is null)
            return TypedResults.NotFound();

        var terms = entity.ToTerms();
        if (terms.Rate is RateTerms.Floating)
        {
            return TypedResults.Problem(
                title: "Schedule unavailable for floating-rate facilities",
                detail: "Benchmark fixings are not yet stored, so floating-rate schedules cannot be computed.",
                statusCode: StatusCodes.Status422UnprocessableEntity);
        }

        var events = entity.Events
            .OrderBy(e => e.Date)
            .ThenBy(e => e.CreatedAt)
            .Select(e => e.ToDomain())
            .ToList();

        var schedule = ScheduleGenerator.Generate(terms, events);
        return TypedResults.Ok(schedule.Select(p => p.ToResponse()).ToList());
    }
}
