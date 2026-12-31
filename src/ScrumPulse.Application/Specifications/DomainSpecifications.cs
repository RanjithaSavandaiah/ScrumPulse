namespace ScrumPulse.Application.Specifications;

using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;

public class WorkItemsFilterSpecification : BaseSpecification<WorkItem>
{
    public WorkItemsFilterSpecification(Guid? sprintId, WorkItemStatus? status, int? skip = null, int? take = null)
        : base(item => (!sprintId.HasValue || item.SprintId == sprintId.Value) &&
                       (!status.HasValue || item.Status == status.Value))
    {
        AddInclude(item => item.Assignee!);
        AddInclude(item => item.PrReviewer!);
        ApplyOrderByDescending(item => item.CreatedAtUtc);

        if (skip.HasValue && take.HasValue)
        {
            ApplyPaging(skip.Value, take.Value);
        }
    }
}

/// <summary>The item with the highest number. Longer keys come first, because as text SP-99 sorts after SP-100.</summary>
public class HighestNumberedWorkItemSpecification : BaseSpecification<WorkItem>
{
    public HighestNumberedWorkItemSpecification() : base(item => item.Key.StartsWith(WorkItem.KeyPrefix))
    {
        ApplyOrderByDescending(item => item.Key.Length);
        ApplyThenByDescending(item => item.Key);
    }
}

public class WorkItemWithRelationsByIdSpecification : BaseSpecification<WorkItem>
{
    public WorkItemWithRelationsByIdSpecification(Guid id)
        : base(item => item.Id == id)
    {
        AddInclude(item => item.Assignee!);
        AddInclude(item => item.PrReviewer!);
        AddInclude(item => item.Sprint!);
    }
}

public class ActiveBlockersSpecification : BaseSpecification<Blocker>
{
    public ActiveBlockersSpecification(Guid? sprintId)
        : base(blocker => (!sprintId.HasValue || blocker.SprintId == sprintId.Value))
    {
        AddInclude(blocker => blocker.RaisedBy!);
        AddInclude(blocker => blocker.WorkItem!);
        ApplyOrderByDescending(blocker => blocker.RaisedAtUtc);
    }
}

