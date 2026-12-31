namespace ScrumPulse.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ScrumPulse.Domain.Entities;

public class BlockerConfiguration : IEntityTypeConfiguration<Blocker>
{
    public void Configure(EntityTypeBuilder<Blocker> builder)
    {
        builder.HasKey(blocker => blocker.Id);

        builder.Property(blocker => blocker.Title)
            .IsRequired()
            .HasMaxLength(300);

        builder.HasOne(blocker => blocker.Sprint)
            .WithMany(sprint => sprint.Blockers)
            .HasForeignKey(blocker => blocker.SprintId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(blocker => blocker.WorkItem)
            .WithMany()
            .HasForeignKey(blocker => blocker.WorkItemId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(blocker => blocker.RaisedBy)
            .WithMany()
            .HasForeignKey(blocker => blocker.RaisedById)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(blocker => new { blocker.SprintId, blocker.ResolvedAtUtc });
        builder.HasIndex(blocker => blocker.RaisedAtUtc);
        builder.Ignore(blocker => blocker.IsResolved);
        builder.Ignore(blocker => blocker.HoursWaiting);
        builder.Ignore(blocker => blocker.IsSlaBreached);
    }
}
