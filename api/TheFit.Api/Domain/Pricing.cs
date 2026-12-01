namespace TheFit.Api.Domain;

/// <summary>What a visitor pays today for a plan.</summary>
public sealed record PlanPrice(long? Price, long? RegularPrice, DateOnly? PromoUntil, long? PerSession, long? PerMonth);

public static class Pricing
{
    /// <summary>
    /// The promo price applies while PromoUntil is today or later; per-session and per-month are rounded to 1,000₫.
    /// </summary>
    public static PlanPrice For(Plan plan, DateOnly today)
    {
        var promoActive = plan.PromoPriceVnd is not null && (plan.PromoUntil is null || plan.PromoUntil >= today);
        var price = promoActive ? plan.PromoPriceVnd : plan.PriceVnd;
        long? perSession = price is { } p && plan.Sessions is > 1 ? (long)Math.Round(p / (double)plan.Sessions / 1000) * 1000 : null;
        long? perMonth = price is { } mp && plan.Sessions is null && plan.ValidityDays is >= 28
            ? (long)Math.Round(mp / (plan.ValidityDays.Value / 30.0) / 1000) * 1000
            : null;

        return new PlanPrice(
            price,
            promoActive ? plan.PriceVnd : null,
            promoActive ? plan.PromoUntil : null,
            perSession,
            perMonth);
    }
}

public static class VietnamTime
{
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh");

    public static DateTime Now(TimeProvider clock) =>
        TimeZoneInfo.ConvertTime(clock.GetUtcNow(), Zone).DateTime;

    public static DateOnly Today(TimeProvider clock) =>
        DateOnly.FromDateTime(Now(clock));
}
