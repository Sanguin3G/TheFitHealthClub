namespace TheFit.Api.Features.Public;

/// <summary>Checks the Cloudflare Turnstile token a form sends. Free, no visible puzzle for most visitors.</summary>
public interface ITurnstile
{
    Task<bool> VerifyAsync(string? token, string? remoteIp, CancellationToken ct);
}

/// <summary>Turnstile:SecretKey from configuration. Without it every form is rejected, so a missing key can't open the door to spam.</summary>
public sealed class CloudflareTurnstile(HttpClient http, IConfiguration config, ILogger<CloudflareTurnstile> logger) : ITurnstile
{
    private sealed record VerifyResult(bool Success);

    public async Task<bool> VerifyAsync(string? token, string? remoteIp, CancellationToken ct)
    {
        var secret = config["Turnstile:SecretKey"];
        if (string.IsNullOrWhiteSpace(secret))
        {
            logger.LogError("Turnstile:SecretKey is not set; the contact form rejects every message.");
            return false;
        }
        if (string.IsNullOrWhiteSpace(token) || token.Length > 2048) return false;

        try
        {
            var fields = new Dictionary<string, string> { ["secret"] = secret, ["response"] = token };
            if (remoteIp is not null) fields["remoteip"] = remoteIp;
            using var response = await http.PostAsync(
                "https://challenges.cloudflare.com/turnstile/v0/siteverify", new FormUrlEncodedContent(fields), ct);
            var result = await response.Content.ReadFromJsonAsync<VerifyResult>(ct);
            return result?.Success == true;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            logger.LogWarning(e, "Turnstile verification failed to complete");
            return false;
        }
    }
}
