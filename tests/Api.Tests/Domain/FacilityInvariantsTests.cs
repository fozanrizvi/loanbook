using Loanbook.Api.Domain;

namespace Loanbook.Api.Tests.Domain;

public class FacilityInvariantsTests
{
    private static FacilityTerms Terms(decimal commitment = 1_000_000m) =>
        new(
            commitment,
            new RateTerms.Fixed(0.08m),
            DayCountConvention.Act360,
            PaymentFrequency.Quarterly,
            AmortizationType.Bullet,
            new DateOnly(2026, 1, 15),
            new DateOnly(2028, 1, 15));

    private static FacilityEvent Draw(DateOnly date, decimal amount) =>
        new(FacilityEventType.Draw, date, amount);

    private static FacilityEvent Paydown(DateOnly date, decimal amount) =>
        new(FacilityEventType.Paydown, date, amount);

    [Fact]
    public void Check_ValidReplay_Passes()
    {
        // Out of chronological order on purpose; Check must sort before replaying.
        FacilityInvariants.Check(Terms(), [
            Paydown(new DateOnly(2026, 6, 1), 400_000m),
            Draw(new DateOnly(2026, 1, 15), 900_000m),
            Draw(new DateOnly(2026, 9, 1), 500_000m),
        ]);
    }

    [Fact]
    public void Check_DrawOverCommitment_Throws()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            FacilityInvariants.Check(Terms(), [
                Draw(new DateOnly(2026, 1, 15), 800_000m),
                Draw(new DateOnly(2026, 3, 1), 300_000m),
            ]));
        Assert.Contains("exceeds commitment", ex.Message);
    }

    [Fact]
    public void Check_PaydownOverBalance_Throws()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            FacilityInvariants.Check(Terms(), [
                Draw(new DateOnly(2026, 1, 15), 500_000m),
                Paydown(new DateOnly(2026, 3, 1), 600_000m),
            ]));
        Assert.Contains("exceeds outstanding balance", ex.Message);
    }

    [Theory]
    [InlineData(2026, 1, 14)] // before origination
    [InlineData(2028, 1, 15)] // on maturity (exclusive)
    public void Check_EventOutsideWindow_Throws(int year, int month, int day)
    {
        Assert.Throws<ArgumentException>(() =>
            FacilityInvariants.Check(Terms(), [Draw(new DateOnly(year, month, day), 100_000m)]));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Check_NonPositiveCommitment_Throws(int commitment)
    {
        Assert.Throws<ArgumentException>(() => FacilityInvariants.Check(Terms(commitment), []));
    }

    [Fact]
    public void Check_NonPositiveEventAmount_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            FacilityInvariants.Check(Terms(), [Draw(new DateOnly(2026, 2, 1), 0m)]));
    }

    [Fact]
    public void Apply_TransitionsBalance()
    {
        var terms = Terms();
        var afterDraw = FacilityInvariants.Apply(terms, 0m, Draw(new DateOnly(2026, 2, 1), 600_000m));
        Assert.Equal(600_000m, afterDraw);

        var afterPaydown = FacilityInvariants.Apply(terms, afterDraw, Paydown(new DateOnly(2026, 3, 1), 150_000m));
        Assert.Equal(450_000m, afterPaydown);
    }
}
