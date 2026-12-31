namespace ScrumPulse.Application.CQRS.Standups;

using Microsoft.EntityFrameworkCore;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Domain.Common;
using ScrumPulse.Domain.Entities;

/// <summary>Saves updates a model suggested and a person checked. The same day again updates the entries.</summary>
public record SaveReviewedStandupsCommand(SaveReviewedStandupsRequest Request, string? ReviewedBy) : ICommand<Result<SavedStandupsResponse>>;

public class SaveReviewedStandupsCommandHandler(IAppDbContext dbContext) : ICommandHandler<SaveReviewedStandupsCommand, Result<SavedStandupsResponse>>
{
    /// <summary>How somebody felt is only known when they say so themselves.</summary>
    private const int MoodNotGiven = 0;

    public async Task<Result<SavedStandupsResponse>> HandleAsync(SaveReviewedStandupsCommand command, CancellationToken cancellationToken = default)
    {
        var request = command.Request;
        var memberIds = request.Standups.Select(standup => standup.TeamMemberId).ToHashSet();

        if (memberIds.Count < request.Standups.Count) return new Invalid("Each person can have one update.");

        if (request.Standups.Any(standup => string.IsNullOrWhiteSpace($"{standup.YesterdaySummary}{standup.TodayPlan}{standup.BlockersText}")))
        {
            return new Invalid("Every update needs some text.");
        }

        if (await dbContext.TeamMembers.CountAsync(member => memberIds.Contains(member.Id), cancellationToken) < memberIds.Count)
        {
            return new Invalid("Somebody in the list is not on the roster of this squad.");
        }

        if (request.SprintId is { } sprintId && !await dbContext.Sprints.AnyAsync(sprint => sprint.Id == sprintId, cancellationToken))
        {
            return new Invalid("The sprint does not exist.");
        }

        // Entries people typed themselves have a time, so they are not found here and never overwritten.
        var today = DateTime.UtcNow.Date;
        var savedToday = await dbContext.DailyStandups
            .Where(standup => standup.StandupDate == today && memberIds.Contains(standup.TeamMemberId))
            .ToListAsync(cancellationToken);

        foreach (var reviewed in request.Standups)
        {
            var standup = savedToday.FirstOrDefault(saved => saved.TeamMemberId == reviewed.TeamMemberId);
            if (standup is null)
            {
                standup = new DailyStandup
                {
                    TeamMemberId = reviewed.TeamMemberId,
                    StandupDate = today,
                    MoodScore = MoodNotGiven,
                    CreatedBy = string.IsNullOrWhiteSpace(command.ReviewedBy) ? "AI scribe" : $"AI scribe (checked by {command.ReviewedBy})"
                };
                dbContext.DailyStandups.Add(standup);
            }

            standup.YesterdaySummary = reviewed.YesterdaySummary?.Trim() ?? string.Empty;
            standup.TodayPlan = reviewed.TodayPlan?.Trim() ?? string.Empty;
            standup.BlockersText = string.IsNullOrWhiteSpace(reviewed.BlockersText) ? null : reviewed.BlockersText.Trim();
            standup.SprintId = request.SprintId ?? standup.SprintId;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return new SavedStandupsResponse(request.Standups.Count);
    }
}
