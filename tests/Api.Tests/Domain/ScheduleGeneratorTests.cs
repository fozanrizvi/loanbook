using Loanbook.Api.Domain;

namespace Loanbook.Api.Tests.Domain;

public class ScheduleGeneratorTests
{
    private static FacilityTerms Terms(
        decimal commitment = 1_000_000m,
        RateTerms? rate = null,
        DayCountConvention dayCount = DayCountConvention.Act360,
        PaymentFrequency frequency = PaymentFrequency.Quarterly,
        AmortizationType amortization = AmortizationType.Bullet,
        string origination = "2026-01-15",
        string maturity = "2027-01-15") =>
        new(commitment, rate ?? new RateTerms.Fixed(0.08m), dayCount, frequency, amortization,
            DateOnly.Parse(origination), DateOnly.Parse(maturity));

    private static FacilityEvent Draw(string date, decimal amount) =>
        new(FacilityEventType.Draw, DateOnly.Parse(date), amount);

    private static FacilityEvent Paydown(string date, decimal amount) =>
        new(FacilityEventType.Paydown, DateOnly.Parse(date), amount);

    [Fact]
    public void Bullet_fixed_quarterly_matches_hand_computed_schedule()
    {
        // 1,000,000 at 8% fixed, ACT/360, quarterly, 2026-01-15 -> 2027-01-15, fully drawn at close.
        // Period days: 90, 91, 92, 92. Interest = 1,000,000 * 0.08 * days/360.
        var schedule = ScheduleGenerator.Generate(Terms(), [Draw("2026-01-15", 1_000_000m)]);

        Assert.Equal(4, schedule.Count);
        Assert.Equal(new[] { 20_000.00m, 20_222.22m, 20_444.44m, 20_444.44m }, schedule.Select(p => p.Interest));
        Assert.Equal(new[] { 0m, 0m, 0m, 1_000_000m }, schedule.Select(p => p.ScheduledPrincipal));
        Assert.All(schedule.SkipLast(1), p => Assert.Equal(1_000_000m, p.ClosingPrincipal));
        Assert.Equal(0m, schedule[^1].ClosingPrincipal);
    }

    [Fact]
    public void StraightLine_monthly_levels_principal_and_extinguishes_balance()
    {
        var terms = Terms(
            commitment: 1_200_000m,
            frequency: PaymentFrequency.Monthly,
            amortization: AmortizationType.StraightLine,
            origination: "2026-01-01",
            maturity: "2027-01-01");

        var schedule = ScheduleGenerator.Generate(terms, [Draw("2026-01-01", 1_200_000m)]);

        Assert.Equal(12, schedule.Count);
        Assert.All(schedule, p => Assert.Equal(100_000m, p.ScheduledPrincipal));
        Assert.Equal(0m, schedule[^1].ClosingPrincipal);
    }

    [Fact]
    public void StraightLine_relevels_after_voluntary_paydown()
    {
        // 1.2M over 12 months = 100k/period; a 200k paydown in period 3 (balance 1,000k -> 800k
        // after the paydown, 10 periods remain incl. current) re-levels to 80k.
        var terms = Terms(
            commitment: 1_200_000m,
            frequency: PaymentFrequency.Monthly,
            amortization: AmortizationType.StraightLine,
            origination: "2026-01-01",
            maturity: "2027-01-01");

        var schedule = ScheduleGenerator.Generate(
            terms, [Draw("2026-01-01", 1_200_000m), Paydown("2026-03-10", 200_000m)]);

        Assert.Equal(100_000m, schedule[1].ScheduledPrincipal);
        Assert.All(schedule.Skip(2), p => Assert.Equal(80_000m, p.ScheduledPrincipal));
        Assert.Equal(0m, schedule[^1].ClosingPrincipal);
    }

    [Fact]
    public void Midperiod_paydown_splits_accrual_at_event_date()
    {
        // 7.2% fixed ACT/360, monthly. Period 2026-01-01 -> 2026-02-01 with 400k paydown on Jan 16:
        // 1,000,000 * 0.072 * 15/360 = 3,000  (Jan 1 -> Jan 16)
        //   600,000 * 0.072 * 16/360 = 1,920  (Jan 16 -> Feb 1)
        var terms = Terms(
            rate: new RateTerms.Fixed(0.072m),
            frequency: PaymentFrequency.Monthly,
            origination: "2026-01-01",
            maturity: "2026-03-01");

        var schedule = ScheduleGenerator.Generate(
            terms, [Draw("2026-01-01", 1_000_000m), Paydown("2026-01-16", 400_000m)]);

        Assert.Equal(4_920m, schedule[0].Interest);
        Assert.Equal(600_000m, schedule[0].ClosingPrincipal);
    }

    [Fact]
    public void Floating_resolves_fixing_at_each_period_start()
    {
        // SOFR + 500 bps. Period 1 (Jan 1, 90 days) fixes at 5.00% -> 10%: 25,000.00
        // Period 2 (Apr 1, 91 days) fixes at 4.75% -> 9.75%: 1,000,000 * 0.0975 * 91/360 = 24,645.83
        var curve = new BenchmarkCurve("SOFR",
        [
            (new DateOnly(2025, 12, 31), 0.0500m),
            (new DateOnly(2026, 3, 30), 0.0475m),
        ]);
        var terms = Terms(
            rate: new RateTerms.Floating("SOFR", 500m),
            origination: "2026-01-01",
            maturity: "2026-07-01");

        var schedule = ScheduleGenerator.Generate(terms, [Draw("2026-01-01", 1_000_000m)], curve);

        Assert.Equal(new[] { 0.10m, 0.0975m }, schedule.Select(p => p.AnnualRate));
        Assert.Equal(new[] { 25_000.00m, 24_645.83m }, schedule.Select(p => p.Interest));
    }

    [Fact]
    public void Short_final_stub_ends_at_maturity()
    {
        var schedule = ScheduleGenerator.Generate(
            Terms(origination: "2026-01-15", maturity: "2026-06-01"),
            [Draw("2026-01-15", 1_000_000m)]);

        Assert.Equal(DateOnly.Parse("2026-04-15"), schedule[^1].Start);
        Assert.Equal(DateOnly.Parse("2026-06-01"), schedule[^1].End);
    }

    [Fact]
    public void Monthend_origination_rolls_on_clamped_dates()
    {
        var schedule = ScheduleGenerator.Generate(
            Terms(frequency: PaymentFrequency.Monthly, origination: "2026-01-31", maturity: "2026-05-31"),
            [Draw("2026-01-31", 1_000_000m)]);

        // AddMonths from origination clamps Feb but preserves the day-31 roll in longer months.
        Assert.Equal(
            new[] { "2026-02-28", "2026-03-31", "2026-04-30", "2026-05-31" },
            schedule.Select(p => p.End.ToString("yyyy-MM-dd")));
    }

    public static TheoryData<AmortizationType, PaymentFrequency> InvariantMatrix => new()
    {
        { AmortizationType.Bullet, PaymentFrequency.Monthly },
        { AmortizationType.Bullet, PaymentFrequency.Quarterly },
        { AmortizationType.StraightLine, PaymentFrequency.Monthly },
        { AmortizationType.StraightLine, PaymentFrequency.Quarterly },
    };

    [Theory]
    [MemberData(nameof(InvariantMatrix))]
    public void Invariants_hold_with_midlife_draw_and_paydown(
        AmortizationType amortization, PaymentFrequency frequency)
    {
        var terms = Terms(
            commitment: 2_000_000m,
            amortization: amortization,
            frequency: frequency,
            origination: "2026-01-15",
            maturity: "2028-01-15");
        var events = new[]
        {
            Draw("2026-01-15", 1_000_000m),
            Draw("2026-06-10", 500_000m),
            Paydown("2027-02-20", 250_000m),
        };

        var schedule = ScheduleGenerator.Generate(terms, events);

        Assert.All(schedule, p => Assert.True(p.ClosingPrincipal >= 0m, "balance must never go negative"));
        Assert.Equal(0m, schedule[^1].ClosingPrincipal);
        // Scheduled principal + voluntary paydowns repay exactly what was drawn.
        Assert.Equal(1_250_000m, schedule.Sum(p => p.ScheduledPrincipal));
        // Periods tile [origination, maturity) with no gaps.
        Assert.Equal(terms.OriginationDate, schedule[0].Start);
        Assert.Equal(terms.MaturityDate, schedule[^1].End);
        Assert.All(schedule.Zip(schedule.Skip(1)), pair => Assert.Equal(pair.First.End, pair.Second.Start));
    }

    [Fact]
    public void Draw_beyond_commitment_throws()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            ScheduleGenerator.Generate(Terms(commitment: 500_000m), [Draw("2026-01-15", 600_000m)]));

        Assert.Contains("exceeds commitment", ex.Message);
    }

    [Fact]
    public void Paydown_beyond_balance_throws()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => ScheduleGenerator.Generate(
            Terms(), [Draw("2026-01-15", 100_000m), Paydown("2026-02-01", 150_000m)]));

        Assert.Contains("exceeds outstanding balance", ex.Message);
    }

    [Fact]
    public void Event_outside_facility_life_throws() =>
        Assert.Throws<ArgumentException>(() =>
            ScheduleGenerator.Generate(Terms(), [Draw("2025-12-31", 100_000m)]));

    [Fact]
    public void Maturity_not_after_origination_throws() =>
        Assert.Throws<ArgumentException>(() =>
            ScheduleGenerator.Generate(Terms(origination: "2026-01-15", maturity: "2026-01-15"), []));
}
