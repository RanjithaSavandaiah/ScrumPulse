namespace ScrumPulse.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ScrumPulse.Domain.Entities;

public class PullRequestReviewLogConfiguration : IEntityTypeConfiguration<PullRequestReviewLog>
{
    public void Configure(EntityTypeBuilder<PullRequestReviewLog> builder)
    {
        builder.HasKey(pullRequest => pullRequest.Id);

        builder.Property(pullRequest => pullRequest.PrTitle)
            .IsRequired()
            .HasMaxLength(300);

        builder.Property(pullRequest => pullRequest.PrNumber)
            .IsRequired()
            .HasMaxLength(50);

        builder.HasOne(pullRequest => pullRequest.Author)
            .WithMany()
            .HasForeignKey(pullRequest => pullRequest.AuthorId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(pullRequest => pullRequest.Reviewer)
            .WithMany()
            .HasForeignKey(pullRequest => pullRequest.ReviewerId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(pullRequest => pullRequest.Sprint)
            .WithMany()
            .HasForeignKey(pullRequest => pullRequest.SprintId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(pullRequest => pullRequest.WorkItem)
            .WithMany()
            .HasForeignKey(pullRequest => pullRequest.WorkItemId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
