namespace ScrumPulse.Application.Integration;

using System.Text.RegularExpressions;

/// <summary>
/// Removes obvious secrets and addresses from imported text. Pattern matching does not catch everything,
/// MetricsOnly is the safe setting.
/// </summary>
public static partial class SensitiveContentRedactor
{
    // Longer text is usually a pasted log or email.
    private const int MaximumRetainedLength = 200;

    private const string Placeholder = "[redacted]";

    /// <summary>Null when nothing useful is left.</summary>
    public static string? Redact(string? text, int maximumRetainedLength = MaximumRetainedLength)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var redacted = StripHtml(text);

        // First, because links can contain a token.
        redacted = AttachmentPattern().Replace(redacted, Placeholder);
        redacted = UrlPattern().Replace(redacted, Placeholder);
        redacted = ConnectionStringPattern().Replace(redacted, Placeholder);
        redacted = SecretAssignmentPattern().Replace(redacted, Placeholder);
        redacted = BearerTokenPattern().Replace(redacted, Placeholder);
        redacted = LongTokenPattern().Replace(redacted, Placeholder);
        redacted = EmailPattern().Replace(redacted, Placeholder);
        redacted = IpAddressPattern().Replace(redacted, Placeholder);

        redacted = WhitespacePattern().Replace(redacted, " ").Trim();

        if (redacted.Length > maximumRetainedLength)
        {
            redacted = string.Concat(redacted.AsSpan(0, maximumRetainedLength), "…");
        }

        // What is left between the placeholders does not mean much.
        return IsMostlyRedacted(redacted) ? null : redacted;
    }

    // Descriptions are HTML, and tags can contain links to attachments.
    private static string StripHtml(string text) => HtmlTagPattern().Replace(text, " ");

    private static bool IsMostlyRedacted(string text)
    {
        if (text.Length == 0)
        {
            return true;
        }

        var placeholderCharacters = text.Split(Placeholder).Length - 1;

        return placeholderCharacters * Placeholder.Length > text.Length / 2;
    }

    [GeneratedRegex(@"<[^>]+>", RegexOptions.Compiled)]
    private static partial Regex HtmlTagPattern();

    /// <summary>Attachments, such as screenshots.</summary>
    [GeneratedRegex(@"\S*(_apis/wit/attachments|\.png|\.jpg|\.jpeg|\.gif|\.bmp|\.pdf|\.docx|\.xlsx)\S*",
        RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex AttachmentPattern();

    [GeneratedRegex(@"\b(?:https?://|www\.|ftp://)\S+", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex UrlPattern();

    [GeneratedRegex(@"\b(Server|Data Source|Initial Catalog|User Id|Password|Pwd|AccountKey|SharedAccessSignature)\s*=\s*[^;\s]+",
        RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex ConnectionStringPattern();

    /// <summary>For example apiKey: abc123 or secret=xyz.</summary>
    [GeneratedRegex(@"\b(api[_-]?key|secret|token|password|passwd|credential|pat)\b\s*[:=]\s*\S+",
        RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex SecretAssignmentPattern();

    [GeneratedRegex(@"\b(Bearer|Basic)\s+[A-Za-z0-9\-._~+/]{10,}=*",
        RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex BearerTokenPattern();

    // Long random strings. Sometimes removes a harmless id.
    [GeneratedRegex(@"\b[A-Za-z0-9+/_\-]{32,}={0,2}\b", RegexOptions.Compiled)]
    private static partial Regex LongTokenPattern();

    [GeneratedRegex(@"\b[\w.+-]+@[\w-]+\.[\w.-]+\b", RegexOptions.Compiled)]
    private static partial Regex EmailPattern();

    [GeneratedRegex(@"\b\d{1,3}(\.\d{1,3}){3}\b", RegexOptions.Compiled)]
    private static partial Regex IpAddressPattern();

    [GeneratedRegex(@"\s{2,}", RegexOptions.Compiled)]
    private static partial Regex WhitespacePattern();
}
