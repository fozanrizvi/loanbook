using Microsoft.EntityFrameworkCore;

namespace Loanbook.Api.Infrastructure;

public sealed class LoanbookDbContext(DbContextOptions<LoanbookDbContext> options) : DbContext(options)
{
    public DbSet<FacilityEntity> Facilities => Set<FacilityEntity>();
    public DbSet<FacilityEventEntity> FacilityEvents => Set<FacilityEventEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(LoanbookDbContext).Assembly);
}
