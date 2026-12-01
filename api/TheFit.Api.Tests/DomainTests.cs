using TheFit.Api.Domain;

namespace TheFit.Api.Tests;

public sealed class ScheduleTests
{
    private static readonly DateOnly Monday = new(2026, 12, 7);

    private static ClassSlot Slot(int id, DayOfWeek day, string time, DateOnly? until = null) => new()
    {
        Id = id, ClassTypeId = 1, Day = day, StartTime = TimeOnly.Parse(time), DurationMinutes = 60, Capacity = 4, ValidUntil = until,
    };

    [Fact]
    public void Expands_weekly_slots_and_applies_exceptions_closures_and_end_dates()
    {
        var slots = new[]
        {
            Slot(1, DayOfWeek.Monday, "07:00"),
            Slot(2, DayOfWeek.Wednesday, "18:00"),
            Slot(3, DayOfWeek.Friday, "19:30"),
            Slot(4, DayOfWeek.Saturday, "09:00", until: Monday.AddDays(-1)), // already ended
        };
        var exceptions = new[]
        {
            new ClassException { ClassSlotId = 2, Date = Monday.AddDays(2), Kind = ExceptionKind.Changed, NewStartTime = new TimeOnly(19, 0) },
        };
        var closures = new[] { new SpecialHours { Date = Monday.AddDays(4), IsClosed = true } };

        var week = Schedule.Expand(Monday, 7, slots, exceptions, closures);

        Assert.Equal(3, week.Count);
        Assert.Equal(OccurrenceStatus.Scheduled, week[0].Status);
        Assert.Equal((OccurrenceStatus.Changed, new TimeOnly(19, 0), new TimeOnly(20, 0)), (week[1].Status, week[1].Start, week[1].End));
        Assert.Equal(OccurrenceStatus.Cancelled, week[2].Status);
    }
}

public sealed class PricingTests
{
    private static readonly DateOnly Today = new(2026, 12, 1);

    [Theory]
    [InlineData("2026-12-31", 2_000_000, 2_400_000L, 167_000)] // promo running: promo price, regular shown struck through
    [InlineData("2026-11-30", 2_400_000, null, 200_000)]       // promo ended: regular price only
    public void Uses_promo_price_only_while_it_runs(string promoUntil, long expected, long? regular, long perSession)
    {
        var plan = new Plan { Sessions = 12, PriceVnd = 2_400_000, PromoPriceVnd = 2_000_000, PromoUntil = DateOnly.Parse(promoUntil) };

        var price = Pricing.For(plan, Today);

        Assert.Equal((expected, regular, perSession), (price.Price!.Value, price.RegularPrice, price.PerSession!.Value));
    }
}
