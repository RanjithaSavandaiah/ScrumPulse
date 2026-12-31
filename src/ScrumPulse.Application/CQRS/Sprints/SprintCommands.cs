namespace ScrumPulse.Application.CQRS.Sprints;

using Microsoft.EntityFrameworkCore;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Domain.Entities;

public record GetSprintsQuery : IQuery<IEnumerable<SprintDto>>;

public class GetSprintsQueryHandler(IAppDbContext dbContext) : IQueryHandler<GetSprintsQuery, IEnumerable<SprintDto>>
{
    public async Task<IEnumerable<SprintDto>> HandleAsync(GetSprintsQuery query, CancellationToken cancellationToken = default)
    {
        var sprints = await dbContext.Sprints
            .AsNoTracking()
            .OrderByDescending(sprint => sprint.StartDate)
            .ToListAsync(cancellationToken);

        return sprints.Select(ToDto);
    }

    internal static SprintDto ToDto(Sprint sprint) => new(
        sprint.Id, sprint.Name, sprint.Goal, sprint.StartDate, sprint.EndDate, sprint.IsActive,
        sprint.CommittedStoryPoints, sprint.DeliveredStoryPoints, sprint.ConfidenceScore,
        sprint.ConfidenceNotes, sprint.DailyWorkingHours, sprint.TeamId);
}

public record CreateSprintCommand(CreateSprintRequest Request, Guid? TeamId) : ICommand<SprintDto>;

public class CreateSprintCommandHandler(IAppDbContext dbContext) : ICommandHandler<CreateSprintCommand, SprintDto>
{
    public async Task<SprintDto> HandleAsync(CreateSprintCommand command, CancellationToken cancellationToken = default)
    {
        var request = command.Request;

        var sprint = new Sprint
        {
            Name = request.Name.Trim(),
            Goal = request.Goal?.Trim() ?? string.Empty,
            StartDate = request.StartDate,
            EndDate = request.EndDate,
            IsActive = request.IsActive,
            CommittedStoryPoints = request.CommittedStoryPoints,
            ConfidenceScore = request.ConfidenceScore,
            ConfidenceNotes = request.ConfidenceNotes,
            DailyWorkingHours = request.DailyWorkingHours,
            TeamId = command.TeamId
        };

        if (sprint.IsActive)
        {
            var activeList = await dbContext.Sprints.Where(candidate => candidate.IsActive).ToListAsync(cancellationToken);
            foreach (var currentSprint in activeList) currentSprint.IsActive = false;
        }

        dbContext.Sprints.Add(sprint);
        await dbContext.SaveChangesAsync(cancellationToken);
        return GetSprintsQueryHandler.ToDto(sprint);
    }
}

public record UpdateSprintCommand(Guid SprintId, UpdateSprintRequest Request) : ICommand<SprintDto?>;

public class UpdateSprintCommandHandler(IAppDbContext dbContext) : ICommandHandler<UpdateSprintCommand, SprintDto?>
{
    public async Task<SprintDto?> HandleAsync(UpdateSprintCommand command, CancellationToken cancellationToken = default)
    {
        var sprint = await dbContext.Sprints.FirstOrDefaultAsync(candidate => candidate.Id == command.SprintId, cancellationToken);
        if (sprint == null) return null;

        var request = command.Request;
        sprint.Name = request.Name.Trim();
        sprint.Goal = request.Goal?.Trim() ?? string.Empty;
        sprint.StartDate = request.StartDate;
        sprint.EndDate = request.EndDate;
        sprint.CommittedStoryPoints = request.CommittedStoryPoints;
        sprint.DeliveredStoryPoints = request.DeliveredStoryPoints;
        if (request.ConfidenceScore > 0) sprint.ConfidenceScore = request.ConfidenceScore;
        if (request.ConfidenceNotes != null) sprint.ConfidenceNotes = request.ConfidenceNotes;
        if (request.DailyWorkingHours > 0) sprint.DailyWorkingHours = request.DailyWorkingHours;

        await dbContext.SaveChangesAsync(cancellationToken);
        return GetSprintsQueryHandler.ToDto(sprint);
    }
}

public record DeleteSprintCommand(Guid SprintId) : ICommand<bool>;

public class DeleteSprintCommandHandler(IAppDbContext dbContext) : ICommandHandler<DeleteSprintCommand, bool>
{
    public async Task<bool> HandleAsync(DeleteSprintCommand command, CancellationToken cancellationToken = default)
    {
        var sprint = await dbContext.Sprints.FirstOrDefaultAsync(candidate => candidate.Id == command.SprintId, cancellationToken);
        if (sprint == null) return false;

        await UnlinkDependentsAsync(dbContext, command.SprintId, cancellationToken);

        bool wasActive = sprint.IsActive;
        dbContext.Sprints.Remove(sprint);

        if (wasActive)
        {
            var next = await dbContext.Sprints
                .Where(candidate => candidate.Id != command.SprintId)
                .OrderByDescending(candidate => candidate.StartDate)
                .FirstOrDefaultAsync(cancellationToken);
            next?.IsActive = true;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static async Task UnlinkDependentsAsync(IAppDbContext dbContext, Guid sprintId, CancellationToken cancellationToken)
    {
        var workItems = await dbContext.WorkItems.Where(workItem => workItem.SprintId == sprintId).ToListAsync(cancellationToken);
        foreach (var workItem in workItems) workItem.SprintId = null;

        var standups = await dbContext.DailyStandups.Where(standup => standup.SprintId == sprintId).ToListAsync(cancellationToken);
        foreach (var standup in standups) standup.SprintId = null;

        var blockers = await dbContext.Blockers.Where(blocker => blocker.SprintId == sprintId).ToListAsync(cancellationToken);
        foreach (var blocker in blockers) blocker.SprintId = null;

        var retros = await dbContext.RetroCards.Where(card => card.SprintId == sprintId).ToListAsync(cancellationToken);
        foreach (var card in retros) card.SprintId = null;

        var actions = await dbContext.RetroActionItems.Where(action => action.SprintId == sprintId).ToListAsync(cancellationToken);
        foreach (var action in actions) action.SprintId = null;

        var pullRequests = await dbContext.PullRequestReviewLogs.Where(pullRequest => pullRequest.SprintId == sprintId).ToListAsync(cancellationToken);
        foreach (var pullRequest in pullRequests) pullRequest.SprintId = null;

        var debts = await dbContext.TechDebtItems.Where(techDebt => techDebt.PayoffSprintId == sprintId).ToListAsync(cancellationToken);
        foreach (var techDebt in debts) techDebt.PayoffSprintId = null;
    }
}

public record ActivateSprintCommand(Guid SprintId) : ICommand<SprintDto?>;

public class ActivateSprintCommandHandler(IAppDbContext dbContext) : ICommandHandler<ActivateSprintCommand, SprintDto?>
{
    public async Task<SprintDto?> HandleAsync(ActivateSprintCommand command, CancellationToken cancellationToken = default)
    {
        var target = await dbContext.Sprints.FirstOrDefaultAsync(sprint => sprint.Id == command.SprintId, cancellationToken);
        if (target == null) return null;

        var others = await dbContext.Sprints.Where(sprint => sprint.IsActive && sprint.Id != command.SprintId).ToListAsync(cancellationToken);
        foreach (var sprint in others) sprint.IsActive = false;

        target.IsActive = true;
        await dbContext.SaveChangesAsync(cancellationToken);
        return GetSprintsQueryHandler.ToDto(target);
    }
}

public record UpdateConfidenceCommand(Guid SprintId, int Score, string? Notes) : ICommand<SprintDto?>;

public class UpdateConfidenceCommandHandler(IAppDbContext dbContext) : ICommandHandler<UpdateConfidenceCommand, SprintDto?>
{
    public async Task<SprintDto?> HandleAsync(UpdateConfidenceCommand command, CancellationToken cancellationToken = default)
    {
        var sprint = await dbContext.Sprints.FirstOrDefaultAsync(candidate => candidate.Id == command.SprintId, cancellationToken);
        if (sprint == null) return null;

        sprint.ConfidenceScore = Math.Clamp(command.Score, 1, 10);
        sprint.ConfidenceNotes = command.Notes;
        await dbContext.SaveChangesAsync(cancellationToken);
        return GetSprintsQueryHandler.ToDto(sprint);
    }
}
