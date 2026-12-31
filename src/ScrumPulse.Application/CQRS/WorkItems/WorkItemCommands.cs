namespace ScrumPulse.Application.CQRS.WorkItems;

using ScrumPulse.Application.CQRS;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Application.Mapping;
using ScrumPulse.Application.Sagas;
using ScrumPulse.Application.Sagas.WorkItemCompletion;
using ScrumPulse.Application.Common.Validation;
using ScrumPulse.Application.Specifications;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;
using ScrumPulse.Domain.Events;

public record GetWorkItemsQuery(
    Guid? SprintId = null,
    WorkItemStatus? Status = null,
    int? Skip = null,
    int? Take = null
) : IQuery<IEnumerable<WorkItemDto>>;

public class GetWorkItemsQueryHandler(IUnitOfWork unitOfWork) : IQueryHandler<GetWorkItemsQuery, IEnumerable<WorkItemDto>>
{
    public async Task<IEnumerable<WorkItemDto>> HandleAsync(GetWorkItemsQuery query, CancellationToken cancellationToken = default)
    {
        var repository = unitOfWork.Repository<WorkItem>();
        var items = await repository.ListAsync(new WorkItemsFilterSpecification(query.SprintId, query.Status, query.Skip, query.Take), cancellationToken);
        return items.ToDtos();
    }
}

public record CreateWorkItemCommand(CreateWorkItemRequest Request) : ICommand<WorkItemDto>;

public class CreateWorkItemCommandHandler(IUnitOfWork unitOfWork, ITenantContext? tenantContext = null) : ICommandHandler<CreateWorkItemCommand, WorkItemDto>
{
    public async Task<WorkItemDto> HandleAsync(CreateWorkItemCommand command, CancellationToken cancellationToken = default)
    {
        var repository = unitOfWork.Repository<WorkItem>();
        // Counting the items instead would hand out a number again after one is deleted.
        var latest = await repository.FirstOrDefaultAsync(new HighestNumberedWorkItemSpecification(), cancellationToken);
        var highest = latest is not null && int.TryParse(latest.Key.AsSpan(WorkItem.KeyPrefix.Length), out var number) ? number : 0;

        var workItem = new WorkItem
        {
            Title = command.Request.Title.Trim(),
            Description = command.Request.Description?.Trim() ?? string.Empty,
            Type = command.Request.Type,
            Priority = command.Request.Priority,
            StoryPoints = command.Request.StoryPoints,
            EstimatedHours = command.Request.EstimatedHours,
            ParentKey = command.Request.ParentKey,
            AssigneeId = command.Request.AssigneeId,
            SprintId = command.Request.SprintId,
            PrNumber = command.Request.PrNumber,
            PrUrl = command.Request.PrUrl,
            PrBranch = command.Request.PrBranch,
            TargetBranch = command.Request.TargetBranch ?? "main",
            Status = WorkItemStatus.Backlog
        };

        await repository.AddAsync(workItem, cancellationToken);

        void Number(int last) => workItem.Key = $"{WorkItem.KeyPrefix}{last}";
        var next = Math.Max(highest, 100) + 1;
        var squad = tenantContext?.CurrentTeamId is { } squadId ? await unitOfWork.Repository<Team>().GetByIdAsync(squadId, cancellationToken) : null;

        if (squad is null)
        {
            Number(next);
            await unitOfWork.CommitAsync(cancellationToken);
        }
        else
        {
            // The squad remembers the last number, so two people adding an item at once get different ones.
            await unitOfWork.CommitWithRetryAsync(squad, team =>
            {
                team.LastWorkItemNumber = Math.Max(team.LastWorkItemNumber + 1, next);
                Number(team.LastWorkItemNumber);
            }, cancellationToken);
        }

        if (workItem.AssigneeId.HasValue)
        {
            var member = await unitOfWork.Repository<TeamMember>().GetByIdAsync(workItem.AssigneeId.Value, cancellationToken);
            workItem.Assignee = member;
        }

        return workItem.ToDto();
    }
}

public record AdvanceWorkItemStageCommand(Guid WorkItemId, AdvanceStageRequest Request) : ICommand<WorkItemDto>;

public class AdvanceWorkItemStageCommandHandler(
    IUnitOfWork unitOfWork,
    WorkItemCompletionSaga completionSaga
) : ICommandHandler<AdvanceWorkItemStageCommand, WorkItemDto>
{
    public async Task<WorkItemDto> HandleAsync(AdvanceWorkItemStageCommand command, CancellationToken cancellationToken = default)
    {
        var repository = unitOfWork.Repository<WorkItem>();
        var workItem = await repository.FirstOrDefaultAsync(new WorkItemWithRelationsByIdSpecification(command.WorkItemId), cancellationToken) ?? throw new KeyNotFoundException($"WorkItem {command.WorkItemId} not found");

        // Moving it back and finishing it again would count the points twice.
        if (workItem.Status == WorkItemStatus.Done)
        {
            throw new InvalidOperationException($"{workItem.Key} is already done. Create a new item for further work.");
        }

        if (command.Request.TargetStatus == WorkItemStatus.Done)
        {
            var sagaContext = new WorkItemCompletionContext
            {
                WorkItemId = command.WorkItemId,
                CustomTimestampUtc = command.Request.CustomTimestampUtc,
                ReviewerId = command.Request.ReviewerId
            };

            return await completionSaga.ExecuteAsync(sagaContext, cancellationToken) switch
            {
                SagaCompleted<WorkItemDto> completed => completed.Result,
                SagaRolledBack<WorkItemDto> rolledBack => throw new InvalidOperationException(rolledBack.Reason)
            };
        }

        var prevStatus = workItem.Status;
        var timestamp = command.Request.CustomTimestampUtc ?? DateTime.UtcNow;
        workItem.Status = command.Request.TargetStatus;

        switch (command.Request.TargetStatus)
        {
            case WorkItemStatus.InProgress when !workItem.PickedUpAtUtc.HasValue:
                workItem.PickedUpAtUtc = timestamp;
                break;
            case WorkItemStatus.PrCreated when !workItem.PrCreatedAtUtc.HasValue:
                LinkPullRequest(workItem, command.Request);
                workItem.PrCreatedAtUtc = timestamp;
                workItem.PrBranch ??= $"feature/{workItem.Key.ToLower()}";
                break;
            case WorkItemStatus.PrApproved when !workItem.PrApprovedAtUtc.HasValue:
                workItem.PrApprovedAtUtc = timestamp;
                if (command.Request.ReviewerId.HasValue) workItem.PrReviewerId = command.Request.ReviewerId;
                break;
            case WorkItemStatus.Merged when !workItem.PrMergedAtUtc.HasValue:
                workItem.PrMergedAtUtc = timestamp;
                workItem.DodMergedToMaster = true;
                break;
            case WorkItemStatus.InQa when !workItem.QaStartedAtUtc.HasValue:
                workItem.QaStartedAtUtc = timestamp;
                break;
        }

        workItem.AddDomainEvent(new WorkItemStageAdvancedEvent(workItem.Id, workItem.Key, prevStatus, workItem.Status, workItem.AssigneeId));
        await unitOfWork.CommitAsync(cancellationToken);

        return workItem.ToDto();
    }

    private static void LinkPullRequest(WorkItem workItem, AdvanceStageRequest request)
    {
        var number = string.IsNullOrWhiteSpace(request.PrNumber) ? workItem.PrNumber : request.PrNumber.Trim();
        var url = string.IsNullOrWhiteSpace(request.PrUrl) ? workItem.PrUrl : request.PrUrl.Trim();

        if (string.IsNullOrWhiteSpace(number) || string.IsNullOrWhiteSpace(url))
        {
            throw new InvalidOperationException("Add the pull request number and link first.");
        }

        // The link is shown to the whole squad, so only web addresses are accepted.
        if (!WebLinkAttribute.IsWebLink(url))
        {
            throw new InvalidOperationException("The pull request link must be a full web address, starting with https://.");
        }

        workItem.PrNumber = number;
        workItem.PrUrl = url;
    }
}
