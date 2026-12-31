namespace ScrumPulse.AI.Evaluation;

using System.Globalization;
using System.Text.RegularExpressions;

/// <summary>
/// Finds figures in generated text that are not in the metrics the model was given. It cannot tell whether a
/// figure was attached to the right metric.
/// </summary>
public static partial class FigureGrounding
{
    /// <summary>The quoted figures that are not in the source.</summary>
    public static IReadOnlyList<string> FindUngroundedFigures(IEnumerable<string> statements, string sourceMetrics)
    {
        var sourceFigures = FigurePattern()
            .Matches(sourceMetrics)
            .Select(match => ParseFigure(match.Value))
            .ToHashSet();

        return
        [
            .. statements
                .SelectMany(statement => FigurePattern().Matches(OneToOnePattern().Replace(statement, string.Empty)))
                .Select(match => match.Value)
                .Where(figure => !MatchesAnySource(figure, sourceFigures))
                .Distinct(StringComparer.Ordinal)
        ];
    }

    /// <summary>6.5 may be quoted as 7.</summary>
    private static bool MatchesAnySource(string quoted, HashSet<decimal> sourceFigures)
    {
        var value = ParseFigure(quoted);
        var decimalPoint = quoted.IndexOf('.');
        var decimals = decimalPoint < 0 ? 0 : quoted.Length - decimalPoint - 1;

        var tolerance = 0.5m;
        for (var index = 0; index < decimals; index++)
        {
            tolerance /= 10;
        }

        return sourceFigures.Any(source => Math.Abs(source - value) <= tolerance);
    }

    private static decimal ParseFigure(string figure) =>
        decimal.TryParse(figure, NumberStyles.Number, CultureInfo.InvariantCulture, out var value)
            ? value
            : decimal.MaxValue;

    // Skips labels such as "Q3" and "v2.1".
    [GeneratedRegex(@"(?<![\p{L}0-9]|[0-9]\.)(?:[0-9]{1,3}(?:,[0-9]{3})+|[0-9]+)(?:\.[0-9]+)?")]
    private static partial Regex FigurePattern();

    [GeneratedRegex(@"\b1:1s?\b")]
    private static partial Regex OneToOnePattern();
}
