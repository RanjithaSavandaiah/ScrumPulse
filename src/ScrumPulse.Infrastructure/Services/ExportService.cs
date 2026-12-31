namespace ScrumPulse.Infrastructure.Services;

using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Application.Services;
using ScrumPulse.Domain.Entities;

public class ExportService(IAppDbContext dbContext) : IExportService
{
    // Items refer back to their sprint.
    private static readonly JsonSerializerOptions ExportFormat = new() { WriteIndented = true, ReferenceHandler = ReferenceHandler.IgnoreCycles };

    public async Task<ExportFileResult?> ExportSprintCsvAsync(Guid sprintId, CancellationToken cancellationToken = default)
    {
        var sprint = await dbContext.Sprints
            .Include(sprintEntity => sprintEntity.WorkItems)
                .ThenInclude(workItemEntity => workItemEntity.Assignee)
            .FirstOrDefaultAsync(sprintEntity => sprintEntity.Id == sprintId, cancellationToken);

        if (sprint == null) return null;

        var builder = new StringBuilder();
        builder.AppendLine("Key,Title,Type,Status,Priority,StoryPoints,Assignee,PickedUpAtUtc,PrCreatedAtUtc,PrApprovedAtUtc,PrMergedAtUtc,QaStartedAtUtc,CompletedAtUtc,DevCycleHours,PrReviewLatencyHours,TotalCycleHours,IsEscapedDefect,DaysInStatus");

        foreach (var item in sprint.WorkItems.OrderBy(workItem => workItem.Key))
        {
            var cleanTitle = EscapeForCsv(item.Title);
            var cleanAssignee = EscapeForCsv(item.Assignee?.Name ?? "Unassigned");
            var pickedUp = item.PickedUpAtUtc?.ToString("o") ?? "";
            var prCreated = item.PrCreatedAtUtc?.ToString("o") ?? "";
            var prApproved = item.PrApprovedAtUtc?.ToString("o") ?? "";
            var prMerged = item.PrMergedAtUtc?.ToString("o") ?? "";
            var qaStarted = item.QaStartedAtUtc?.ToString("o") ?? "";
            var completed = item.CompletedAtUtc?.ToString("o") ?? "";
            builder.AppendLine($"\"{EscapeForCsv(item.Key)}\",\"{cleanTitle}\",{item.Type},{item.Status},{item.Priority},{item.StoryPoints},\"{cleanAssignee}\",\"{pickedUp}\",\"{prCreated}\",\"{prApproved}\",\"{prMerged}\",\"{qaStarted}\",\"{completed}\",{item.DevCycleTimeHours ?? 0},{item.PrReviewLatencyHours ?? 0},{item.TotalCycleTimeHours ?? 0},{item.IsEscapedDefect},{item.DaysInCurrentStatus}");
        }

        var preamble = Encoding.UTF8.GetPreamble();
        var bytes = preamble.Concat(Encoding.UTF8.GetBytes(builder.ToString())).ToArray();
        var cleanSprintName = Regex.Replace(sprint.Name, @"[^a-zA-Z0-9_\-]", "_");

        return new ExportFileResult(bytes, "text/csv", $"{cleanSprintName}_Report_{DateTime.UtcNow:yyyyMMdd}.csv");
    }

    /// <summary>Excel treats text that starts with one of these as a formula.</summary>
    private static string EscapeForCsv(string text)
    {
        var escaped = text.Replace("\"", "\"\"");
        return escaped.Length > 0 && "=+-@\t\r".Contains(escaped[0]) ? "'" + escaped : escaped;
    }

    public async Task<ExportFileResult> ExportJsonAsync(bool includeOneToOneFeedback = false, CancellationToken cancellationToken = default)
    {
        var sprints = await dbContext.Sprints.Include(sprint => sprint.WorkItems).AsNoTracking().ToListAsync(cancellationToken);
        var members = await dbContext.TeamMembers.AsNoTracking().ToListAsync(cancellationToken);
        var blockers = await dbContext.Blockers.AsNoTracking().ToListAsync(cancellationToken);
        List<Monthly1on1Feedback> feedbacks = includeOneToOneFeedback
            ? await dbContext.Monthly1on1Feedbacks.AsNoTracking().ToListAsync(cancellationToken)
            : [];
        var kudos = await dbContext.KudosCards.AsNoTracking().ToListAsync(cancellationToken);
        var leaves = await dbContext.TeamLeaves.AsNoTracking().ToListAsync(cancellationToken);
        var holidays = await dbContext.PublicHolidays.AsNoTracking().ToListAsync(cancellationToken);
        var standups = await dbContext.DailyStandups.AsNoTracking().ToListAsync(cancellationToken);

        var bundle = new
        {
            ExportedAtUtc = DateTime.UtcNow,
            Platform = "ScrumPulse",
            Sprints = sprints,
            TeamMembers = members,
            Blockers = blockers,
            MonthlyFeedbacks = feedbacks,
            Kudos = kudos,
            Leaves = leaves,
            PublicHolidays = holidays,
            DailyStandups = standups
        };

        var bytes = JsonSerializer.SerializeToUtf8Bytes(bundle, ExportFormat);
        return new ExportFileResult(bytes, "application/json", $"ScrumPulse_Export_{DateTime.UtcNow:yyyyMMdd}.json");
    }
}
