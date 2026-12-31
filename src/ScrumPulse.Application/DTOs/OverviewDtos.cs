namespace ScrumPulse.Application.DTOs;

/// <param name="PatternsChecked">How many patterns could be checked with the data there is.</param>
public record OverviewDto(DateTime? LastSyncedAtUtc, int SprintsChecked, int PatternsChecked, IReadOnlyList<SprintPatternDto> Patterns);

/// <param name="State">Recurring, Emerging or Possible.</param>
/// <param name="Trend">Improving, Worsening or Steady. Null after a single sprint.</param>
/// <param name="Limit">From this value on the pattern counts as present.</param>
public record SprintPatternDto(
    string Id,
    string Name,
    string State,
    string? Trend,
    string Unit,
    double Limit,
    IReadOnlyList<PatternValueDto> Values,
    string Meaning,
    string Question);

/// <param name="Value">Null when the sprint has no data for it.</param>
public record PatternValueDto(string Sprint, double? Value);
