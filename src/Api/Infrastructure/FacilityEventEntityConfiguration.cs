using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Loanbook.Api.Infrastructure;

public sealed class FacilityEventEntityConfiguration : IEntityTypeConfiguration<FacilityEventEntity>
{
    public void Configure(EntityTypeBuilder<FacilityEventEntity> builder)
    {
        builder.ToTable("facility_events", t =>
            t.HasCheckConstraint("ck_facility_events_amount_positive", "amount > 0"));

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(e => e.FacilityId).HasColumnName("facility_id");
        builder.Property(e => e.Type).HasColumnName("type").HasConversion<string>().HasMaxLength(20);
        builder.Property(e => e.Date).HasColumnName("date");
        builder.Property(e => e.Amount).HasColumnName("amount").HasPrecision(18, 2);
        builder.Property(e => e.CreatedAt).HasColumnName("created_at");

        builder.HasIndex(e => new { e.FacilityId, e.Date });
    }
}
