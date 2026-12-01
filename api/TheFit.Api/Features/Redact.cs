namespace TheFit.Api.Features;

/// <summary>
/// Hides most of a visitor's contact details wherever they don't need to be read in full:
/// notification emails, alerts and logs. The admin shows them masked until "Hiện" is pressed.
/// </summary>
public static class Redact
{
    /// <summary>"0912345678" → "09•• ••• 678".</summary>
    public static string? Phone(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone)) return null;
        var digits = new string(phone.Where(char.IsDigit).ToArray());
        return digits.Length < 6 ? "•••" : $"{digits[..2]}•• ••• {digits[^3..]}";
    }

    /// <summary>"minh.nguyen@gmail.com" → "m•••@gmail.com".</summary>
    public static string? Email(string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) return null;
        var at = email.IndexOf('@');
        return at <= 0 ? "•••" : $"{email[0]}•••{email[at..]}";
    }

    /// <summary>"Nguyễn Văn Minh" → "Minh N." (Vietnamese names put the given name last).</summary>
    public static string ShortName(string name)
    {
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length < 2 ? name : $"{parts[^1]} {char.ToUpper(parts[0][0])}.";
    }
}
