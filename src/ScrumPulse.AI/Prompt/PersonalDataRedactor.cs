namespace ScrumPulse.AI.Prompt;

using System.Text.RegularExpressions;

/// <summary>
/// Removes names and email addresses of squad members before text goes to a model provider. First names that
/// are also ordinary words are removed too.
/// </summary>
public sealed partial class PersonalDataRedactor
{
    public const string Placeholder = "[team member]";

    private readonly Regex? _namePattern;

    /// <summary>The current user is matched as a whole only, because it is often a role such as "Scrum Master".</summary>
    public PersonalDataRedactor(IEnumerable<string> rosterNames, string? currentUser = null)
    {
        HashSet<string> terms = [with(StringComparer.OrdinalIgnoreCase)];

        foreach (var name in rosterNames)
        {
            // Some names carry a role, as in "Priya Desai (QA)".
            var bareName = ParenthesisedPattern().Replace(name, " ").Trim();
            terms.Add(bareName);
            terms.UnionWith(NameSeparatorPattern().Split(bareName).Where(part => part.Length > 1));
        }

        if (!string.IsNullOrWhiteSpace(currentUser))
        {
            terms.Add(currentUser.Trim());
        }

        terms.RemoveWhere(string.IsNullOrWhiteSpace);

        if (terms.Count > 0)
        {
            // Longest first, so a full name becomes one placeholder.
            var alternatives = string.Join('|', terms.OrderByDescending(term => term.Length).Select(Regex.Escape));

            _namePattern = new Regex(
                $@"(?<![\p{{L}}\p{{N}}])(?:{alternatives})(?![\p{{L}}\p{{N}}])",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }
    }

    public string Redact(string text)
    {
        var withoutEmails = EmailPattern().Replace(text, Placeholder);
        return _namePattern?.Replace(withoutEmails, Placeholder) ?? withoutEmails;
    }

    [GeneratedRegex(@"\([^)]*\)")]
    private static partial Regex ParenthesisedPattern();

    [GeneratedRegex(@"[^\p{L}\p{N}'’]+")]
    private static partial Regex NameSeparatorPattern();

    [GeneratedRegex(@"[^\s@<>()]+@[^\s@<>()]+\.[^\s@<>()]+")]
    private static partial Regex EmailPattern();
}
