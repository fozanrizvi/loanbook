using Loanbook.Api.Domain;
using Loanbook.Api.Infrastructure;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Loanbook.Api.Features.Facilities;

public static class FacilityEventEndpoints
{
    public static void Map(RouteGroupBuilder facilities)
    {
        facilities.MapPost("/{id:guid}/events", Create);
        facilities.MapGet("/{id:guid}/events", List);
    }

    private static async Task<Results<Created<FacilityEventResponse>, NotFound, ValidationProblem>> Create(
        Guid id,
        RecordEventRequest request,
        LoanbookDbContext db,
        CancellationToken ct)
    {
        var entity = await db.Facilities
            .Include(f => f.Events)
            .SingleOrDefaultAsync(f => f.Id == id, ct);
        if (entity is null)
            return TypedResults.NotFound();

        var terms = entity.ToTerms();
        var errors = FacilityValidation.Validate(request, terms);
        if (errors.Count > 0)
            return TypedResults.ValidationProblem(errors);

        // Replays existing events plus the candidate; a draw over commitment or paydown over
        // balance throws InvalidOperationException, mapped to 409 by DomainExceptionHandler.
        var replay = entity.Events
            .OrderBy(e => e.Date)
            .ThenBy(e => e.CreatedAt)
            .Select(e => e.ToDomain())
            .Append(request.ToDomain())
            .ToList();
        FacilityInvariants.Check(terms, replay);

        var evt = new FacilityEventEntity
        {
            Id = Guid.CreateVersion7(),
            FacilityId = id,
            Type = request.Type,
            Date = request.Date,
            Amount = request.Amount,
            CreatedAt = DateTime.UtcNow,
        };
        db.FacilityEvents.Add(evt);
        await db.SaveChangesAsync(ct);

        return TypedResults.Created($"/facilities/{id}/events/{evt.Id}", evt.ToResponse());
    }

    private static async Task<Results<Ok<List<FacilityEventResponse>>, NotFound>> List(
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

        var events = entity.Events
            .OrderBy(e => e.Date)
            .ThenBy(e => e.CreatedAt)
            .Select(e => e.ToResponse())
            .ToList();

        return TypedResults.Ok(events);
    }
}
