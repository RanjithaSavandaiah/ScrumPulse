namespace ScrumPulse.Application.Reports;

using ScrumPulse.Domain.Enums;

internal static class ReportFigures
{
    private static readonly string[] RemovedStates = ["Removed", "Cut"];

    public static bool IsStoryOrBug(WorkItemType type) => type is WorkItemType.UserStory or WorkItemType.Bug;

    /// <summary>Boards count these as done, but nobody did them.</summary>
    public static bool IsRemoved(string? boardState) => RemovedStates.Contains(boardState, StringComparer.OrdinalIgnoreCase);

    public static double? Average(IEnumerable<double?> values) =>
        values.Average() is { } average ? Math.Round(average, 1) : null;

    /// <summary>One item that waited for months does not change it, unlike the average.</summary>
    public static double? Median(IEnumerable<double?> values)
    {
        double[] sorted = [.. values.OfType<double>().Order()];
        if (sorted.Length == 0) return null;

        var middle = sorted.Length / 2;
        return Math.Round(sorted.Length % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2, 1);
    }
}
