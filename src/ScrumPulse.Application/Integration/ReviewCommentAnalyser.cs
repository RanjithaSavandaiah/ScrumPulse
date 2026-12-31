namespace ScrumPulse.Application.Integration;

using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

/// <param name="IsFromRosterMember">Comments of the client's reviewers are counted, but not attributed.</param>
public readonly record struct ReviewComment(int PullRequestId, string Text, bool IsFromRosterMember);

/// <summary>
/// Finds themes in review comments by keyword. The text is not stored or sent anywhere, only counts and themes
/// are kept.
/// </summary>
public static partial class ReviewCommentAnalyser
{
    /// <summary>
    /// The first match wins, so security comes first and approval last ("looks good, but add a null check").
    /// </summary>
    private static readonly (ReviewCommentTheme Theme, string[] Keywords)[] ThemeKeywords =
    [
        (ReviewCommentTheme.Security,
            ["injection", "sanitis", "sanitiz", "xss", "csrf", "auth", "permission", "secret",
             "credential", "token", "vulnerab", "escape"]),

        (ReviewCommentTheme.ErrorHandling,
            ["null", "exception", "try", "catch", "edge case", "error handling", "validate",
             "guard", "boundary", "fail"]),

        (ReviewCommentTheme.TestCoverage,
            ["test", "coverage", "unit test", "assert", "mock", "spec", "untested"]),

        (ReviewCommentTheme.Performance,
            ["performance", "n+1", "slow", "query", "index", "allocat", "memory", "cache",
             "optimis", "optimiz"]),

        (ReviewCommentTheme.DesignAndDuplication,
            ["duplicat", "extract", "refactor", "coupling", "responsibilit", "abstraction",
             "pattern", "separate"]),

        (ReviewCommentTheme.NamingAndReadability,
            ["naming", "rename", "readab", "variable name", "typo", "formatting", "convention"]),

        (ReviewCommentTheme.Documentation,
            ["comment", "document", "readme", "explain", "docstring", "xml doc"]),

        (ReviewCommentTheme.Clarification,
            ["why ", "what is", "should we", "could you clarify", "not sure", "question"]),

        (ReviewCommentTheme.Approval,
            ["lgtm", "looks good", "nice", "ship it", "approved", "great work", "👍"])
    ];

    private static readonly ReviewCommentTheme[] ActionableThemes =
    [
        ReviewCommentTheme.Security,
        ReviewCommentTheme.ErrorHandling,
        ReviewCommentTheme.TestCoverage,
        ReviewCommentTheme.Performance,
        ReviewCommentTheme.DesignAndDuplication,
        ReviewCommentTheme.NamingAndReadability,
        ReviewCommentTheme.Documentation
    ];

    /// <summary>A theme on this many pull requests concerns the whole squad.</summary>
    private const int SquadPatternThreshold = 3;

    /// <summary>With fewer actionable comments than this, reviews are probably just approvals.</summary>
    private const double RubberStampRatio = 0.2;

    public static ReviewInsightReport Analyse(IEnumerable<ReviewComment> comments)
    {
        var commentList = comments.Where(comment => !string.IsNullOrWhiteSpace(comment.Text)).ToList();

        if (commentList.Count == 0)
        {
            return ReviewInsightReport.Empty;
        }

        var themeOccurrences = new Dictionary<ReviewCommentTheme, List<int>>();
        var themeRecurrences = new Dictionary<ReviewCommentTheme, int>();
        HashSet<string> seenPhraseHashes = [with(StringComparer.Ordinal)];
        var actionableCount = 0;

        foreach (var comment in commentList)
        {
            var theme = Classify(comment.Text);

            if (!themeOccurrences.TryGetValue(theme, out var pullRequestIds))
            {
                pullRequestIds = [];
                themeOccurrences[theme] = pullRequestIds;
            }

            pullRequestIds.Add(comment.PullRequestId);

            if (ActionableThemes.Contains(theme))
            {
                actionableCount++;
            }

            if (!seenPhraseHashes.Add(HashNormalised(comment.Text)))
            {
                themeRecurrences[theme] = themeRecurrences.GetValueOrDefault(theme) + 1;
            }
        }

        var themes = themeOccurrences
            .Select(entry => new ReviewThemeSummary(
                entry.Key,
                entry.Value.Count,
                entry.Value.Distinct().Count(),
                themeRecurrences.GetValueOrDefault(entry.Key)))
            .OrderByDescending(summary => summary.DistinctPullRequestCount)
            .ThenByDescending(summary => summary.OccurrenceCount)
            .ToList();

        return new ReviewInsightReport(
            commentList.Count,
            actionableCount,
            themes,
            BuildCoachingSignals(themes, commentList.Count, actionableCount));
    }

    private static IReadOnlyList<string> BuildCoachingSignals(
        IReadOnlyList<ReviewThemeSummary> themes,
        int totalComments,
        int actionableComments)
    {
        List<string> signals = [];

        foreach (var theme in themes.Where(summary =>
                     summary.Theme != ReviewCommentTheme.Approval &&
                     summary.Theme != ReviewCommentTheme.Unclassified &&
                     summary.DistinctPullRequestCount >= SquadPatternThreshold))
        {
            signals.Add(
                $"{DescribeTheme(theme.Theme)} came up on {theme.DistinctPullRequestCount} separate pull " +
                "requests. A recurring theme across reviewers is usually worth a tech talk or a lint rule " +
                "rather than another round of comments.");
        }

        foreach (var theme in themes.Where(summary => summary.RecurringPhraseCount >= 2))
        {
            signals.Add(
                $"The same {DescribeTheme(theme.Theme).ToLowerInvariant()} point was repeated " +
                $"{theme.RecurringPhraseCount} times nearly word for word. When a reviewer has to restate " +
                "something, the message is usually not landing.");
        }

        if (totalComments >= 10 && (double)actionableComments / totalComments < RubberStampRatio)
        {
            signals.Add(
                "Most review comments requested no change. That can mean the code is clean, or that " +
                "reviews are being approved without being read - worth checking which.");
        }

        return signals;
    }

    private static ReviewCommentTheme Classify(string text)
    {
        var lowered = text.ToLowerInvariant();

        foreach (var (theme, keywords) in ThemeKeywords)
        {
            if (keywords.Any(keyword => lowered.Contains(keyword, StringComparison.Ordinal)))
            {
                return theme;
            }
        }

        return ReviewCommentTheme.Unclassified;
    }

    /// <summary>Hash without code, digits and punctuation, to recognise a comment that is made again.</summary>
    private static string HashNormalised(string text)
    {
        var normalised = CodeSpanPattern().Replace(text.ToLowerInvariant(), " ");
        normalised = NonLetterPattern().Replace(normalised, " ");
        normalised = WhitespacePattern().Replace(normalised, " ").Trim();

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalised)));
    }

    private static string DescribeTheme(ReviewCommentTheme theme) => theme switch
    {
        ReviewCommentTheme.Security => "Security",
        ReviewCommentTheme.ErrorHandling => "Error handling and edge cases",
        ReviewCommentTheme.TestCoverage => "Test coverage",
        ReviewCommentTheme.Performance => "Performance",
        ReviewCommentTheme.DesignAndDuplication => "Design and duplication",
        ReviewCommentTheme.NamingAndReadability => "Naming and readability",
        ReviewCommentTheme.Documentation => "Documentation",
        ReviewCommentTheme.Clarification => "Clarifying questions",
        _ => "Review feedback"
    };

    [GeneratedRegex(@"`[^`]*`|```[\s\S]*?```", RegexOptions.Compiled)]
    private static partial Regex CodeSpanPattern();

    [GeneratedRegex(@"[^a-z\s]", RegexOptions.Compiled)]
    private static partial Regex NonLetterPattern();

    [GeneratedRegex(@"\s{2,}", RegexOptions.Compiled)]
    private static partial Regex WhitespacePattern();
}
