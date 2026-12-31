namespace ScrumPulse.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ScrumPulse.Domain.Entities;

public class WorkItemConfiguration : IEntityTypeConfiguration<WorkItem>
{
    public void Configure(EntityTypeBuilder<WorkItem> builder)
    {
        builder.HasKey(workItem => workItem.Id);

        builder.Property(workItem => workItem.Title)
            .IsRequired()
            .HasMaxLength(300);

        // When two people finish an item at once, the second one gets an error instead of counting the points twice.
        builder.Property(workItem => workItem.Status)
            .IsConcurrencyToken();

        builder.HasOne(workItem => workItem.Assignee)
            .WithMany()
            .HasForeignKey(workItem => workItem.AssigneeId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(workItem => workItem.Sprint)
            .WithMany(sprint => sprint.WorkItems)
            .HasForeignKey(workItem => workItem.SprintId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(workItem => workItem.PrReviewer)
            .WithMany()
            .HasForeignKey(workItem => workItem.PrReviewerId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.Property(workItem => workItem.ExternalId)
            .HasMaxLength(64);

        builder.Property(workItem => workItem.BoardState)
            .HasMaxLength(100);

        builder.Property(workItem => workItem.ExternalUrl)
            .HasMaxLength(500);

        builder.Property(workItem => workItem.ParentKey)
            .HasMaxLength(64);

        builder.Property(workItem => workItem.ParentBoardState)
            .HasMaxLength(100);

        builder.Property(workItem => workItem.TitleFingerprint)
            .HasMaxLength(32);

        builder.HasIndex(workItem => new { workItem.SprintId, workItem.Status });
        builder.HasIndex(workItem => new { workItem.TeamId, workItem.ParentKey });
        builder.HasIndex(workItem => workItem.AssigneeId);
        builder.HasIndex(workItem => workItem.CreatedAtUtc);

        // Used by every sync. Not unique, because a deleted item can have the same id.
        builder.HasIndex(workItem => new { workItem.TeamId, workItem.Origin, workItem.ExternalId });

        builder.Ignore(workItem => workItem.StatusEnteredAtUtc);
        builder.Ignore(workItem => workItem.DaysInCurrentStatus);
        builder.Ignore(workItem => workItem.PickupLatencyHours);
        builder.Ignore(workItem => workItem.DevCycleTimeHours);
        builder.Ignore(workItem => workItem.PrReviewLatencyHours);
        builder.Ignore(workItem => workItem.PrMergeLatencyHours);
        builder.Ignore(workItem => workItem.QaTestingLatencyHours);
        builder.Ignore(workItem => workItem.TotalCycleTimeHours);
    }
}
