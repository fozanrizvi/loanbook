using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Loanbook.Api.Infrastructure;

public sealed class FacilityEntityConfiguration : IEntityTypeConfiguration<FacilityEntity>
{
    public void Configure(EntityTypeBuilder<FacilityEntity> builder)
    {
        builder.ToTable("facilities", t =>
        {
            t.HasCheckConstraint("ck_facilities_commitment_positive", "commitment > 0");
            t.HasCheckConstraint("ck_facilities_dates", "maturity_date > origination_date");
            t.HasCheckConstraint(
                "ck_facilities_rate_shape",
                "(rate_type = 'Fixed' AND fixed_annual_rate IS NOT NULL AND floating_benchmark_index IS NULL AND floating_spread_bps IS NULL)"
                + " OR (rate_type = 'Floating' AND fixed_annual_rate IS NULL AND floating_benchmark_index IS NOT NULL AND floating_spread_bps IS NOT NULL)");
        });

        builder.HasKey(f => f.Id);
        // Ids are client-generated (Guid v7); without this EF assumes store-generation and
        // marks graph-discovered children with set keys as Modified instead of Added.
        builder.Property(f => f.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(f => f.Commitment).HasColumnName("commitment").HasPrecision(18, 2);
        builder.Property(f => f.RateType).HasColumnName("rate_type").HasConversion<string>().HasMaxLength(20);
        builder.Property(f => f.FixedAnnualRate).HasColumnName("fixed_annual_rate").HasPrecision(9, 6);
        builder.Property(f => f.FloatingBenchmarkIndex).HasColumnName("floating_benchmark_index").HasMaxLength(20);
        builder.Property(f => f.FloatingSpreadBps).HasColumnName("floating_spread_bps").HasPrecision(9, 4);
        builder.Property(f => f.DayCount).HasColumnName("day_count").HasConversion<string>().HasMaxLength(20);
        builder.Property(f => f.PaymentFrequency).HasColumnName("payment_frequency").HasConversion<string>().HasMaxLength(20);
        builder.Property(f => f.Amortization).HasColumnName("amortization").HasConversion<string>().HasMaxLength(20);
        builder.Property(f => f.OriginationDate).HasColumnName("origination_date");
        builder.Property(f => f.MaturityDate).HasColumnName("maturity_date");
        builder.Property(f => f.CreatedAt).HasColumnName("created_at");
        builder.Property(f => f.UpdatedAt).HasColumnName("updated_at");

        builder.HasMany(f => f.Events)
            .WithOne()
            .HasForeignKey(e => e.FacilityId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
