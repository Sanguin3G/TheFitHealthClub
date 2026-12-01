namespace TheFit.Api.Domain;

/// <summary>Text in the site's three languages. Vietnamese is required; others fall back to it.</summary>
public sealed class LocalizedText
{
    public string Vi { get; set; } = "";
    public string? En { get; set; }
    public string? Zh { get; set; }

    public string Get(string? lang) => lang switch
    {
        "en" when !string.IsNullOrWhiteSpace(En) => En,
        "zh" when !string.IsNullOrWhiteSpace(Zh) => Zh,
        _ => Vi,
    };
}
