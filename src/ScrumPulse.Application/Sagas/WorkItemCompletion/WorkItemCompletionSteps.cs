namespace ScrumPulse.Application.Sagas.WorkItemCompletion;

using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;
using ScrumPulse.Domain.Events;

/// <summary>
/// Loads the item and remembers its state. Open quality gates do not block completion and are not ticked
/// either.
/// </summary>
public class ValidateQualityGatesStep(IUnitOfWork unitOfWork) : ISagaStep<WorkItemCompletionContext>
{
    public string StepName => "ValidateQualityGates";

    public async Task<bool> ExecuteAsync(WorkItemCompletionContext context, CancellationToken cancellationToken = default)
    {
        var workItemRepo = unitOfWork.Repository<WorkItem>();
        var workItem = await workItemRepo.GetByIdAsync(context.WorkItemId, cancellationToken);
        if (workItem == null) return false;

        context.WorkItem = workItem;
        context.OriginalStatus = workItem.Status;
        context.OriginalCompletedAt = workItem.CompletedAtUtc;
        return true;
    }

    public Task CompensateAsync(WorkItemCompletionContext context, CancellationToken cancellationToken = default)
    {
        return Task.CompletedTask;
    }
}

public class TransitionWorkItemStatusStep(IUnitOfWork unitOfWork) : ISagaStep<WorkItemCompletionContext>
{
    public string StepName => "TransitionWorkItemStatus";

    public async Task<bool> ExecuteAsync(WorkItemCompletionContext context, CancellationToken cancellationToken = default)
    {
        if (context.WorkItem == null) return false;

        var timestamp = context.CustomTimestampUtc ?? DateTime.UtcNow;
        context.WorkItem.Status = WorkItemStatus.Done;
        context.WorkItem.CompletedAtUtc = timestamp;

        context.WorkItem.AddDomainEvent(new WorkItemCompletedEvent(
            context.WorkItem.Id,
            context.WorkItem.Key,
            context.WorkItem.Title,
            context.WorkItem.StoryPoints,
            context.WorkItem.SprintId,
            context.WorkItem.AssigneeId,
            context.WorkItem.TotalCycleTimeHours,
            context.WorkItem.IsEscapedDefect
        ));

        await unitOfWork.CommitAsync(cancellationToken);
        return true;
    }

    public async Task CompensateAsync(WorkItemCompletionContext context, CancellationToken cancellationToken = default)
    {
        if (context.WorkItem != null)
        {
            context.WorkItem.Status = context.OriginalStatus;
            context.WorkItem.CompletedAtUtc = context.OriginalCompletedAt;
            context.WorkItem.ClearDomainEvents();
            await unitOfWork.CommitAsync(cancellationToken);
        }
    }
}

public class RecalculateSprintVelocityStep(IUnitOfWork unitOfWork) : ISagaStep<WorkItemCompletionContext>
{
    public string StepName => "RecalculateSprintVelocity";

    public async Task<bool> ExecuteAsync(WorkItemCompletionContext context, CancellationToken cancellationToken = default)
    {
        if (context.WorkItem?.SprintId == null) return true;

        var sprintRepo = unitOfWork.Repository<Sprint>();
        var sprint = await sprintRepo.GetByIdAsync(context.WorkItem.SprintId.Value, cancellationToken);
        if (sprint == null) return true;

        context.Sprint = sprint;
        context.DeliveredPointsAdded = context.WorkItem.StoryPoints;

        await unitOfWork.CommitWithRetryAsync(sprint, current => current.DeliveredStoryPoints += context.DeliveredPointsAdded, cancellationToken);
        return true;
    }

    public async Task CompensateAsync(WorkItemCompletionContext context, CancellationToken cancellationToken = default)
    {
        if (context.Sprint != null && context.DeliveredPointsAdded > 0)
        {
            await unitOfWork.CommitWithRetryAsync(
                context.Sprint,
                sprint => sprint.DeliveredStoryPoints = Math.Max(0, sprint.DeliveredStoryPoints - context.DeliveredPointsAdded),
                cancellationToken);
        }
    }
}
