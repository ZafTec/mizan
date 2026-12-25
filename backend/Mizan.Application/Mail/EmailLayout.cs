using System.Net;
using System.Text;
using Mizan.Application.Interfaces;

namespace Mizan.Application.Mail;

/// <summary>One part of an email's body. Each renders itself for HTML and for the plain text beside it.</summary>
public abstract record EmailPart
{
    /// <summary>Text a person or a setting wrote: an empty line starts a paragraph, a line break stays one.</summary>
    public sealed record Words(string Text) : EmailPart;

    /// <summary>The one thing to do, as a button. The address follows in small print for a client that drops the button.</summary>
    public sealed record Action(string Label, string Url) : EmailPart;

    public sealed record Facts(IReadOnlyList<(string Label, string Value)> Rows) : EmailPart;

    public sealed record Links(IReadOnlyList<(string Label, string Url)> Rows) : EmailPart;
}

/// <summary>
/// Pure. The one layout of every email Mizan sends (#157): the logo and name, a white card with the message, and a
/// footer that says why it came. Tables and inline styles, because Outlook and Gmail drop the rest; the card takes
/// the width of a phone. Every value is escaped here, so a caller passes text and never HTML.
/// </summary>
public static class EmailLayout
{
    /// <summary>The logo travels in the message (<c>SmtpEmailSender</c>), so it shows where remote pictures are blocked.</summary>
    public const string LogoContentId = "mizan-logo";

    // The app's light theme (frontend/app/globals.css) as hex, which every mail client reads.
    private const string Page = "#fbfaf7";
    private const string Line = "#e3dfd6";
    private const string Ink = "#1a1815";
    private const string Quiet = "#55514a";
    private const string Link = "#1e6f68";
    private const string Font = "font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,Helvetica,Arial,sans-serif";

    /// <param name="footer">Why the person gets this email.</param>
    /// <param name="footerLink">A link that belongs to the footer, such as turning news off.</param>
    public static OutgoingEmail Build(
        string to, string subject, string? name, IReadOnlyList<EmailPart> parts, string footer, (string Label, string Url)? footerLink = null)
    {
        var greeting = string.IsNullOrWhiteSpace(name) ? "Hello," : $"Hello {name.Trim()},";
        return new OutgoingEmail(to, subject, Html(subject, greeting, parts, footer, footerLink), Text(greeting, parts, footer, footerLink));
    }

    private static string Text(string greeting, IEnumerable<EmailPart> parts, string footer, (string Label, string Url)? footerLink)
    {
        var blocks = new List<string> { greeting };
        blocks.AddRange(parts.Select(part => part switch
        {
            EmailPart.Words words => words.Text.Trim(),
            EmailPart.Action action => $"{action.Label}: {action.Url}",
            EmailPart.Facts facts => string.Join('\n', facts.Rows.Select(r => $"{r.Label}: {r.Value}")),
            EmailPart.Links links => string.Join('\n', links.Rows.Select(r => $"{r.Label}: {r.Url}")),
            _ => string.Empty,
        }));
        blocks.Add(footerLink is { } link ? $"{footer} {link.Label}: {link.Url}" : footer);
        return string.Join("\n\n", blocks.Where(b => b.Length > 0)) + "\n";
    }

    private static string Html(
        string subject, string greeting, IReadOnlyList<EmailPart> parts, string footer, (string Label, string Url)? footerLink)
    {
        var body = new StringBuilder(Paragraph(greeting));
        foreach (var part in parts) body.Append(Render(part));

        var opening = parts.OfType<EmailPart.Words>().FirstOrDefault()?.Text.Trim().ReplaceLineEndings(" ") ?? subject;
        if (opening.Length > 120) opening = opening[..120];
        var small = $"{Font};font-size:13px;line-height:20px;color:{Quiet}";
        var after = footerLink is { } link ? $" <a href=\"{Escape(link.Url)}\" style=\"color:{Quiet};text-decoration:underline\">{Escape(link.Label)}</a>" : string.Empty;

        return $"""
            <!doctype html>
            <html lang="en">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width,initial-scale=1">
            <meta name="color-scheme" content="light">
            <title>{Escape(subject)}</title>
            </head>
            <body style="margin:0;padding:0;background:{Page}">
            <div style="display:none;max-height:0;overflow:hidden">{Escape(opening)}</div>
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background:{Page}"><tr><td align="center" style="padding:32px 16px">
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="max-width:560px">
            <tr><td style="padding:0 0 20px">
            <table role="presentation" cellpadding="0" cellspacing="0"><tr>
            <td style="padding-right:10px"><img src="cid:{LogoContentId}" width="32" height="36" alt="" style="display:block;border:0"></td>
            <td style="{Font};font-size:20px;line-height:36px;color:{Ink}">Mizan</td>
            </tr></table>
            </td></tr>
            <tr><td style="background:#ffffff;border:1px solid {Line};padding:28px 24px 12px">{body}</td></tr>
            <tr><td style="padding:20px 0 0;{small}">{Escape(footer)}{after}</td></tr>
            </table>
            </td></tr></table>
            </body>
            </html>
            """;
    }

    private static string Render(EmailPart part) => part switch
    {
        EmailPart.Words words => string.Concat(words.Text.Trim()
            .Replace("\r\n", "\n")
            .Split("\n\n", StringSplitOptions.RemoveEmptyEntries)
            .Select(Paragraph)),
        EmailPart.Action action =>
            $"<table role=\"presentation\" cellpadding=\"0\" cellspacing=\"0\" style=\"margin:8px 0 20px\"><tr><td style=\"background:{Ink}\">"
            + $"<a href=\"{Escape(action.Url)}\" style=\"display:inline-block;padding:14px 24px;{Font};font-size:16px;line-height:20px;color:#ffffff;text-decoration:none\">{Escape(action.Label)}</a>"
            + "</td></tr></table>"
            + $"<p style=\"margin:0 0 16px;{Font};font-size:13px;line-height:20px;color:{Quiet}\">If the button does not work, paste this into your browser:<br><span style=\"word-break:break-all\">{Escape(action.Url)}</span></p>",
        EmailPart.Facts facts =>
            $"<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"margin:4px 0 16px;border-top:1px solid {Line}\">"
            + string.Concat(facts.Rows.Select(r =>
                $"<tr><td style=\"padding:10px 12px 10px 0;border-bottom:1px solid {Line};{Font};font-size:15px;line-height:22px;color:{Quiet}\">{Escape(r.Label)}</td>"
                + $"<td align=\"right\" style=\"padding:10px 0;border-bottom:1px solid {Line};{Font};font-size:15px;line-height:22px;color:{Ink}\">{Escape(r.Value)}</td></tr>"))
            + "</table>",
        EmailPart.Links links =>
            $"<p style=\"margin:0 0 16px;{Font};font-size:16px;line-height:28px\">"
            + string.Join("<br>", links.Rows.Select(r => $"<a href=\"{Escape(r.Url)}\" style=\"color:{Link};text-decoration:underline\">{Escape(r.Label)}</a>"))
            + "</p>",
        _ => string.Empty,
    };

    private static string Paragraph(string text) =>
        $"<p style=\"margin:0 0 16px;{Font};font-size:16px;line-height:26px;color:{Ink}\">{Escape(text.Trim('\n')).Replace("\n", "<br>")}</p>";

    private static string Escape(string value) => WebUtility.HtmlEncode(value);
}
