namespace ScrumPulse.Application.Sagas.WorkItemCompletion;

using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;

public class WorkItemCompletionContext
{
    public Guid WorkItemId { get; set; }
    public DateTime? CustomTimestampUtc { get; set; }
    public Guid? ReviewerId { get; set; }
    
    public WorkItem? WorkItem { get; set; }
    public WorkItemStatus OriginalStatus { get; set; }
    public DateTime? OriginalCompletedAt { get; set; }
    public int DeliveredPointsAdded { get; set; }
    public Sprint? Sprint { get; set; }
}
