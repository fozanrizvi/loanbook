using Loanbook.Api.Domain;
using Loanbook.Api.Infrastructure;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Loanbook.Api.Features.Facilities;

public static class FacilityEndpoints
{
    public static IEndpointRouteBuilder MapFacilities(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/facilities").WithTags("Facilities");

        group.MapPost("/", Create);
        group.MapGet("/", List);
        group.MapGet("/{id:guid}", GetById);
        group.MapPut("/{id:guid}", Update);
        group.MapDelete("/{id:guid}", Delete);

        FacilityEventEndpoints.Map(group);
        FacilityScheduleEndpoint.Map(group);

        return app;
    }

    private static async Task<Results<Created<FacilityResponse>, ValidationProblem>> Create(
        FacilityTermsRequest request,
        LoanbookDbContext db,
        CancellationToken ct)
    {
        var errors = FacilityValidation.Validate(request);
        if (errors.Count > 0)
            return TypedResults.ValidationProblem(errors);

        var terms = request.ToDomain();
        FacilityInvariants.Check(terms, []);

        var now = DateTime.UtcNow;
        var entity = new FacilityEntity { Id = Guid.CreateVersion7(), CreatedAt = now, UpdatedAt = now };
        entity.ApplyTerms(terms);

        db.Facilities.Add(entity);
        await db.SaveChangesAsync(ct);

        return TypedResults.Created($"/facilities/{entity.Id}", entity.ToResponse());
    }

    private static async Task<Ok<List<FacilityResponse>>> List(
        LoanbookDbContext db,
        CancellationToken ct,
        int page = 1,
        int pageSize = 50)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 200);

        var entities = await db.Facilities
            .AsNoTracking()
            .OrderBy(f => f.CreatedAt)
            .ThenBy(f => f.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return TypedResults.Ok(entities.Select(f => f.ToResponse()).ToList());
    }

    private static async Task<Results<Ok<FacilityResponse>, NotFound>> GetById(
        Guid id,
        LoanbookDbContext db,
        CancellationToken ct)
    {
        var entity = await db.Facilities.AsNoTracking().SingleOrDefaultAsync(f => f.Id == id, ct);
        return entity is null ? TypedResults.NotFound() : TypedResults.Ok(entity.ToResponse());
    }

    private static async Task<Results<Ok<FacilityResponse>, NotFound, ValidationProblem, ProblemHttpResult>> Update(
        Guid id,
        FacilityTermsRequest request,
        LoanbookDbContext db,
        CancellationToken ct)
    {
        var errors = FacilityValidation.Validate(request);
        if (errors.Count > 0)
            return TypedResults.ValidationProblem(errors);

        var entity = await db.Facilities
            .Include(f => f.Events)
            .SingleOrDefaultAsync(f => f.Id == id, ct);
        if (entity is null)
            return TypedResults.NotFound();

        var newTerms = request.ToDomain();

        // Existing events conflicting with the new terms are a state conflict, not a malformed
        // request, so the global ArgumentException -> 400 mapping is deliberately bypassed here.
        try
        {
            FacilityInvariants.Check(newTerms, entity.Events.Select(e => e.ToDomain()).ToList());
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return TypedResults.Problem(
                title: "Existing events conflict with the new terms",
                detail: ex.Message,
                statusCode: StatusCodes.Status409Conflict);
        }

        entity.ApplyTerms(newTerms);
        entity.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);

        return TypedResults.Ok(entity.ToResponse());
    }

    private static async Task<Results<NoContent, NotFound>> Delete(
        Guid id,
        LoanbookDbContext db,
        CancellationToken ct)
    {
        var deleted = await db.Facilities.Where(f => f.Id == id).ExecuteDeleteAsync(ct);
        return deleted == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
    }
}
