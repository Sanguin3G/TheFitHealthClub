namespace TheFit.Api.Domain;

/// <summary>What a visitor pays today for a plan.</summary>
public sealed record PlanPrice(long? Price, long? RegularPrice, DateOnly? PromoUntil, long? PerSession);

public static class Pricing
{
    /// <summary>The promo price applies while PromoUntil is today or later; per-session is rounded to 1,000₫.</summary>
    public static PlanPrice For(Plan plan, DateOnly today)
    {
        var promoActive = plan.PromoPriceVnd is not null && (plan.PromoUntil is null || plan.PromoUntil >= today);
        var price = promoActive ? plan.PromoPriceVnd : plan.PriceVnd;
        long? perSession = price is { } p && plan.Sessions is > 1 ? (long)Math.Round(p / (double)plan.Sessions / 1000) * 1000 : null;

        return new PlanPrice(
            price,
            promoActive ? plan.PriceVnd : null,
            promoActive ? plan.PromoUntil : null,
            perSession);
    }
}

public static class VietnamTime
{
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh");

    public static DateOnly Today(TimeProvider clock) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), Zone).DateTime);
}
