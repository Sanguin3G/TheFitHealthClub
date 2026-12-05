using System.Text;
using TheFit.Api.Domain;

namespace TheFit.Api.Features.Public;

/// <summary>
/// Who the emails come from: the name, logo, address and phone from Thông tin chung, and the website's address for
/// links ("Mở Hộp thư"). SiteUrl is null on test setups (no links or logo then; the text says where to look instead).
/// </summary>
public sealed record EmailBrand(string Name, string? LogoUrl, string? Address, string? Phone, string? SiteUrl)
{
    public static readonly EmailBrand Default = new("The Fit Gym & Pilates", null, null, null, null);

    public string? Link(string path) => SiteUrl is null ? null : SiteUrl.TrimEnd('/') + path;

    public static EmailBrand From(SiteSettings? site, string? siteUrl)
    {
        if (site is null) return Default with { SiteUrl = siteUrl };
        var logo = site.LogoUrl switch
        {
            null or "" => null,
            var u when u.StartsWith("https://", StringComparison.OrdinalIgnoreCase) => u,
            var u when u.StartsWith('/') && siteUrl is not null => siteUrl.TrimEnd('/') + u,
            _ => null,
        };
        return new EmailBrand(
            string.IsNullOrWhiteSpace(site.BrandName) ? Default.Name : site.BrandName.Trim(),
            logo,
            string.IsNullOrWhiteSpace(site.Address.Vi) ? null : site.Address.Vi.Trim(),
            site.Contacts.FirstOrDefault(c => c.Kind == ContactKind.Phone)?.Value,
            siteUrl);
    }
}

/// <summary>One finished email: the plain-text version (for old mail apps and previews) and the designed HTML.</summary>
public sealed record EmailContent(string Text, string Html);

public enum EmailTone { Info, Good, Warn, Danger }

/// <summary>
/// Builds every email the website sends in one look: a dark green band with the logo, a clear title, short blocks
/// (details, quotes, lists, figures, a button into the admin) and a signature. Each block also writes its plain-text
/// version, so the two never drift apart. Inline styles and tables only: that is what Gmail and Outlook understand.
/// </summary>
public sealed class EmailComposer(EmailBrand brand, string eyebrow, string? preheader = null)
{
    // The website's colours (main.css, light theme).
    private const string Ink = "#1b1f1c", Muted = "#5f5c55", Line = "#e4ddd0", Green = "#1f3a2e", GreenHi = "#2d5242",
        Oak = "#8a6a3f", Gold = "#d0ab70", Cream = "#f3efe7", Paper = "#fffdf9", Tint = "#f6f1e7";
    private const string Font = "Arial,Helvetica,sans-serif";

    private readonly StringBuilder html = new();
    private readonly StringBuilder text = new();
    private string footerNote = "Đổi người nhận ở Quản trị → Email.";

    public EmailBrand Brand => brand;

    public EmailComposer Title(string title)
    {
        html.Append($"""<h1 style="margin:0 0 10px;font:700 22px/1.3 {Font};color:{Green};">{E(title)}</h1>""");
        text.AppendLine(title).AppendLine(new string('=', Math.Min(title.Length, 48))).AppendLine();
        return this;
    }

    public EmailComposer Lead(string lead)
    {
        html.Append($"""<p style="margin:0 0 20px;font:16px/1.55 {Font};color:{Ink};">{E(lead)}</p>""");
        text.AppendLine(lead).AppendLine();
        return this;
    }

    public EmailComposer Paragraph(string body)
    {
        html.Append($"""<p style="margin:0 0 16px;font:15px/1.6 {Font};color:{Ink};">{E(body)}</p>""");
        text.AppendLine(body).AppendLine();
        return this;
    }

    /// <summary>Small grey line under a block ("và 3 đánh giá khác", where the full phone number is).</summary>
    public EmailComposer Note(string note)
    {
        html.Append($"""<p style="margin:0 0 16px;font:13px/1.5 {Font};color:{Muted};">{E(note)}</p>""");
        text.AppendLine(note).AppendLine();
        return this;
    }

    /// <summary>A small heading that starts a part of the email ("Trang web", "Đánh giá").</summary>
    public EmailComposer Section(string heading)
    {
        html.Append($"""<p style="margin:26px 0 10px;padding-top:18px;border-top:1px solid {Line};font:700 12px/1.4 {Font};letter-spacing:.08em;text-transform:uppercase;color:{Oak};">{E(heading)}</p>""");
        text.AppendLine().AppendLine(heading.ToUpperInvariant()).AppendLine(new string('-', Math.Min(heading.Length, 48)));
        return this;
    }

    /// <summary>Label → value rows. Empty values are left out, so an unanswered question never shows as a dash.</summary>
    public EmailComposer Details(params (string Label, string? Value)[] rows)
    {
        var shown = rows.Where(r => !string.IsNullOrWhiteSpace(r.Value)).ToList();
        if (shown.Count == 0) return this;
        html.Append("""<table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="margin:0 0 20px;border-collapse:collapse;">""");
        foreach (var (label, value) in shown)
        {
            html.Append($"""
                <tr><td style="padding:9px 12px 9px 0;border-bottom:1px solid {Line};width:36%;vertical-align:top;font:13px/1.45 {Font};color:{Muted};">{E(label)}</td><td style="padding:9px 0;border-bottom:1px solid {Line};vertical-align:top;font:15px/1.45 {Font};color:{Ink};">{E(value)}</td></tr>
                """);
            text.AppendLine($"{label}: {value}");
        }
        html.Append("</table>");
        text.AppendLine();
        return this;
    }

    /// <summary>The customer's own words (a message, a review, a problem description), set apart with a gold bar.</summary>
    public EmailComposer Quote(string? body, string? caption = null)
    {
        if (string.IsNullOrWhiteSpace(body)) return this;
        var cap = caption is null ? "" : $"""<div style="margin:0 0 6px;font:700 12px/1.4 {Font};letter-spacing:.06em;text-transform:uppercase;color:{Oak};">{E(caption)}</div>""";
        html.Append($"""
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="margin:0 0 20px;"><tr><td style="background:{Tint};border-left:4px solid {Oak};border-radius:0 8px 8px 0;padding:14px 16px;">{cap}<div style="font:15px/1.6 {Font};color:{Ink};white-space:pre-wrap;">{E(body.Trim())}</div></td></tr></table>
            """);
        if (caption is not null) text.AppendLine($"{caption}:");
        foreach (var line in body.Trim().Split('\n')) text.AppendLine($"  │ {line.TrimEnd('\r')}");
        text.AppendLine();
        return this;
    }

    public sealed record Item(string Title, string? Meta = null, string? Quote = null, string? Badge = null);

    /// <summary>A short list of people or things (several enquiries, waiting reviews), one row each.</summary>
    public EmailComposer Items(IEnumerable<Item> items)
    {
        html.Append($"""<table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="margin:0 0 20px;border-collapse:collapse;border-top:1px solid {Line};">""");
        foreach (var item in items)
        {
            var badge = item.Badge is null ? "" : $"""<span style="display:inline-block;margin-left:6px;padding:1px 8px;border-radius:999px;background:{Tint};font:12px/1.6 {Font};color:{Oak};white-space:nowrap;">{E(item.Badge)}</span>""";
            var meta = item.Meta is null ? "" : $"""<div style="margin-top:2px;font:13px/1.5 {Font};color:{Muted};">{E(item.Meta)}</div>""";
            var quote = string.IsNullOrWhiteSpace(item.Quote) ? "" : $"""<div style="margin-top:8px;padding:8px 12px;background:{Tint};border-left:3px solid {Gold};border-radius:0 6px 6px 0;font:14px/1.55 {Font};color:{Ink};white-space:pre-wrap;">{E(item.Quote.Trim())}</div>""";
            html.Append($"""<tr><td style="padding:12px 0;border-bottom:1px solid {Line};"><div style="font:700 15px/1.45 {Font};color:{Ink};">{E(item.Title)}{badge}</div>{meta}{quote}</td></tr>""");

            text.AppendLine($"• {item.Title}{(item.Badge is null ? "" : $" [{item.Badge}]")}");
            if (item.Meta is not null) text.AppendLine($"  {item.Meta}");
            if (!string.IsNullOrWhiteSpace(item.Quote)) text.AppendLine($"  “{item.Quote.Trim().ReplaceLineEndings(" ")}”");
        }
        html.Append("</table>");
        text.AppendLine();
        return this;
    }

    /// <summary>A coloured box for what matters most: advice on an alert, "nothing to do this week".</summary>
    public EmailComposer Callout(EmailTone tone, string body, string? heading = null)
    {
        var (bg, bar, head) = ToneColors(tone);
        var h = heading is null ? "" : $"""<div style="margin:0 0 4px;font:700 15px/1.45 {Font};color:{head};">{E(heading)}</div>""";
        html.Append($"""
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="margin:0 0 20px;"><tr><td style="background:{bg};border:1px solid {bar};border-left:4px solid {bar};border-radius:8px;padding:14px 16px;">{h}<div style="font:15px/1.55 {Font};color:{Ink};">{E(body)}</div></td></tr></table>
            """);
        if (heading is not null) text.AppendLine($"» {heading}");
        text.AppendLine(body).AppendLine();
        return this;
    }

    public sealed record Stat(string Label, string Value, string? Change = null, EmailTone ChangeTone = EmailTone.Info);

    /// <summary>Big numbers side by side (the report's headline figures), with the change since last time.</summary>
    public EmailComposer Stats(IReadOnlyList<Stat> stats)
    {
        if (stats.Count == 0) return this;
        var width = 100 / stats.Count;
        html.Append("""<table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="margin:0 0 22px;border-collapse:separate;border-spacing:0;"><tr>""");
        for (var i = 0; i < stats.Count; i++)
        {
            var s = stats[i];
            var gap = i < stats.Count - 1 ? "padding-right:8px;" : "";
            var change = s.Change is null ? "" : $"""<div style="margin-top:4px;font:700 12px/1.4 {Font};color:{ToneColors(s.ChangeTone).Head};">{E(s.Change)}</div>""";
            html.Append($"""
                <td width="{width}%" style="{gap}vertical-align:top;"><table role="presentation" width="100%" cellpadding="0" cellspacing="0"><tr><td style="background:{Tint};border-radius:10px;padding:14px 12px;text-align:center;"><div style="font:700 28px/1.1 {Font};color:{Green};">{E(s.Value)}</div><div style="margin-top:6px;font:12px/1.35 {Font};color:{Muted};">{E(s.Label)}</div>{change}</td></tr></table></td>
                """);
            text.AppendLine($"{s.Label}: {s.Value}{(s.Change is null ? "" : $" ({s.Change})")}");
        }
        html.Append("</tr></table>");
        text.AppendLine();
        return this;
    }

    /// <summary>"Which pages, which channels": a name, a thin bar sized against the largest, and the count.</summary>
    public EmailComposer Bars(string caption, IReadOnlyList<(string Name, int Count)> rows)
    {
        if (rows.Count == 0) return this;
        var max = Math.Max(1, rows.Max(r => r.Count));
        html.Append($"""<div style="margin:4px 0 8px;font:13px/1.4 {Font};color:{Muted};">{E(caption)}</div><table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="margin:0 0 18px;">""");
        text.AppendLine($"{caption}:");
        foreach (var (name, count) in rows)
        {
            var pct = Math.Max(3, (int)Math.Round(count * 100.0 / max));
            html.Append($"""
                <tr><td style="padding:4px 10px 4px 0;width:38%;font:14px/1.4 {Font};color:{Ink};">{E(name)}</td><td style="padding:4px 0;"><table role="presentation" width="100%" cellpadding="0" cellspacing="0"><tr><td width="{pct}%" style="background:{GreenHi};height:10px;border-radius:5px;font-size:0;line-height:0;">&nbsp;</td><td style="font-size:0;line-height:0;">&nbsp;</td></tr></table></td><td style="padding:4px 0 4px 10px;width:44px;text-align:right;font:700 14px/1.4 {Font};color:{Ink};">{count}</td></tr>
                """);
            text.AppendLine($"  {name}: {count}");
        }
        html.Append("</table>");
        text.AppendLine();
        return this;
    }

    /// <summary>One progress bar with a label, e.g. how much of the website content has been checked.</summary>
    public EmailComposer Progress(string label, int percent)
    {
        var pct = Math.Clamp(percent, 0, 100);
        var fill = pct == 0 ? "" : $"""<td width="{pct}%" style="background:{GreenHi};height:12px;border-radius:6px;font-size:0;line-height:0;">&nbsp;</td>""";
        var rest = pct == 100 ? "" : """<td style="font-size:0;line-height:0;">&nbsp;</td>""";
        html.Append($"""
            <div style="margin:0 0 6px;font:14px/1.4 {Font};color:{Ink};">{E(label)} <strong style="color:{Green};">{pct}%</strong></div><table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="margin:0 0 18px;background:{Line};border-radius:6px;"><tr>{fill}{rest}</tr></table>
            """);
        text.AppendLine($"{label}: {pct}%").AppendLine();
        return this;
    }

    public sealed record Todo(string Label, string? Path = null);

    /// <summary>"Việc cần làm": the few things waiting for the owner, each a link straight to the right admin page.</summary>
    public EmailComposer Todos(IReadOnlyList<Todo> todos, string heading = "Việc cần làm")
    {
        if (todos.Count == 0) return this;
        html.Append($"""<table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="margin:0 0 22px;"><tr><td style="background:#fbf6ec;border:1px solid #ecdcbc;border-radius:10px;padding:14px 16px;"><div style="margin:0 0 6px;font:700 15px/1.45 {Font};color:{Green};">{E(heading)}</div>""");
        text.AppendLine($"» {heading}");
        foreach (var t in todos)
        {
            var link = t.Path is null ? null : brand.Link(t.Path);
            var label = link is null
                ? E(t.Label)
                : $"""<a href="{E(link)}" style="color:{Green};text-decoration:underline;">{E(t.Label)}</a>""";
            html.Append($"""<div style="padding:5px 0;font:15px/1.5 {Font};color:{Ink};"><span style="color:{Oak};font-weight:700;">→</span>&nbsp; {label}</div>""");
            text.AppendLine($"  → {t.Label}{(link is null ? "" : $": {link}")}");
        }
        html.Append("</td></tr></table>");
        text.AppendLine();
        return this;
    }

    /// <summary>Muted box for technical lines (times, IPs, browser), useful to the developer, ignorable for the owner.</summary>
    public EmailComposer Technical(string? body, string caption = "Chi tiết kỹ thuật")
    {
        if (string.IsNullOrWhiteSpace(body)) return this;
        html.Append($"""
            <div style="margin:0 0 6px;font:12px/1.4 {Font};color:{Muted};">{E(caption)}</div><div style="margin:0 0 20px;padding:10px 12px;background:#f4f3f0;border:1px solid {Line};border-radius:6px;font:12px/1.55 Consolas,Menlo,monospace;color:{Muted};white-space:pre-wrap;word-break:break-word;">{E(body.Trim())}</div>
            """);
        text.AppendLine($"{caption}:").AppendLine(body.Trim()).AppendLine();
        return this;
    }

    /// <summary>
    /// The one thing to do next, as a big button into the admin. Without a website address (test setups) it becomes a
    /// line saying where to go instead ("Mở Quản trị → Hộp thư").
    /// </summary>
    public EmailComposer Button(string label, string path, string where)
    {
        var link = brand.Link(path);
        if (link is null)
        {
            html.Append($"""<p style="margin:8px 0 20px;font:700 15px/1.5 {Font};color:{Green};">Mở {E(where)}</p>""");
            text.AppendLine($"Mở {where}.").AppendLine();
            return this;
        }
        html.Append($"""
            <table role="presentation" cellpadding="0" cellspacing="0" style="margin:8px 0 22px;"><tr><td style="background:{Green};border-radius:999px;"><a href="{E(link)}" style="display:inline-block;padding:13px 26px;font:700 15px/1.2 {Font};color:#ffffff;text-decoration:none;border-radius:999px;">{E(label)} &rarr;</a></td></tr></table>
            """);
        text.AppendLine($"{label}: {link}").AppendLine();
        return this;
    }

    /// <summary>The grey line under the signature, e.g. where to change who receives this email.</summary>
    public EmailComposer FooterNote(string note)
    {
        footerNote = note;
        return this;
    }

    public EmailContent Build(string? title = null)
    {
        var logo = brand.LogoUrl is null
            ? ""
            : $"""<td width="56" style="padding-right:14px;vertical-align:middle;"><img src="{E(brand.LogoUrl)}" width="48" height="48" alt="" style="display:block;width:48px;height:48px;border-radius:50%;border:1px solid {Gold};"></td>""";
        var pre = preheader is null
            ? ""
            : $"""<div style="display:none;font-size:1px;line-height:1px;max-height:0;max-width:0;opacity:0;overflow:hidden;mso-hide:all;">{E(preheader)}&#8199;&#847;&#8199;&#847;&#8199;&#847;&#8199;&#847;&#8199;&#847;</div>""";

        var contact = string.Join(" · ", new[] { brand.Address, brand.Phone }.Where(x => !string.IsNullOrWhiteSpace(x)));
        var site = brand.SiteUrl is null ? null : new Uri(brand.SiteUrl).Host;
        var signature = new StringBuilder();
        signature.Append($"""<div style="font:700 14px/1.5 {Font};color:{Green};">{E(brand.Name)}</div>""");
        if (contact.Length > 0) signature.Append($"""<div style="font:13px/1.5 {Font};color:{Muted};">{E(contact)}</div>""");
        if (site is not null) signature.Append($"""<div style="font:13px/1.5 {Font};"><a href="{E(brand.SiteUrl!)}" style="color:{Oak};text-decoration:none;">{E(site)}</a></div>""");

        var doc = $"""
            <!doctype html>
            <html lang="vi"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><meta name="color-scheme" content="light only"><meta name="supported-color-schemes" content="light only"><title>{E(title ?? eyebrow)}</title></head>
            <body style="margin:0;padding:0;background:{Cream};-webkit-text-size-adjust:100%;">
            {pre}
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background:{Cream};"><tr><td align="center" style="padding:24px 12px;">
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="max-width:600px;background:{Paper};border:1px solid {Line};border-radius:12px;border-collapse:separate;overflow:hidden;">
            <tr><td style="background:{Green};padding:18px 24px;border-bottom:3px solid {Gold};">
            <table role="presentation" cellpadding="0" cellspacing="0"><tr>{logo}<td style="vertical-align:middle;"><div style="font:700 17px/1.3 {Font};color:{Cream};">{E(brand.Name)}</div><div style="margin-top:3px;font:700 11px/1.4 {Font};letter-spacing:.12em;text-transform:uppercase;color:{Gold};">{E(eyebrow)}</div></td></tr></table>
            </td></tr>
            <tr><td style="padding:28px 24px 8px;">{html}</td></tr>
            <tr><td style="padding:18px 24px 22px;border-top:1px solid {Line};background:#fbf9f4;">{signature}</td></tr>
            </table>
            <p style="margin:14px 0 0;max-width:600px;font:12px/1.5 {Font};color:{Muted};text-align:center;">Email tự động từ trang web {E(brand.Name)}. {E(footerNote)}</p>
            </td></tr></table>
            </body></html>
            """;

        var plain = new StringBuilder();
        plain.AppendLine($"{brand.Name.ToUpperInvariant()} · {eyebrow}").AppendLine();
        plain.Append(text);
        plain.AppendLine("—");
        plain.AppendLine(brand.Name);
        if (contact.Length > 0) plain.AppendLine(contact);
        if (brand.SiteUrl is not null) plain.AppendLine(brand.SiteUrl);
        plain.AppendLine().AppendLine($"Email tự động từ trang web. {footerNote}");
        return new EmailContent(plain.ToString(), doc);
    }

    private static (string Bg, string Bar, string Head) ToneColors(EmailTone tone) => tone switch
    {
        EmailTone.Good => ("#edf4ef", "#4c8a67", "#2f6b4a"),
        EmailTone.Warn => ("#fcf4e6", "#c98a2b", "#8a5a12"),
        EmailTone.Danger => ("#fbecea", "#c0392b", "#9b2b20"),
        _ => ("#eef2ef", "#7c9a8a", Muted),
    };

    /// <summary>Escapes only what HTML needs (&amp; &lt; &gt; quotes): Vietnamese letters stay readable in the source.</summary>
    public static string E(string? value) => string.IsNullOrEmpty(value)
        ? ""
        : value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;").Replace("'", "&#39;");

    /// <summary>"▲ 3 so với kỳ trước", "▼ 2 …" or "Bằng kỳ trước", with a colour that matches.</summary>
    public static (string Text, EmailTone Tone) Change(int current, int previous, string versus = "kỳ trước") =>
        (current - previous) switch
        {
            > 0 and var d => ($"▲ {d} so với {versus}", EmailTone.Good),
            < 0 and var d => ($"▼ {-d} so với {versus}", EmailTone.Warn),
            _ => ($"Bằng {versus}", EmailTone.Info),
        };
}
