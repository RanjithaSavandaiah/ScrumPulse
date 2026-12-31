namespace ScrumPulse.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ScrumPulse.Domain.Entities;

public class DailyStandupConfiguration : IEntityTypeConfiguration<DailyStandup>
{
    public void Configure(EntityTypeBuilder<DailyStandup> builder)
    {
        builder.HasKey(standup => standup.Id);

        builder.HasOne(standup => standup.TeamMember)
            .WithMany()
            .HasForeignKey(standup => standup.TeamMemberId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(standup => new { standup.SprintId, standup.StandupDate });
        builder.HasIndex(standup => new { standup.TeamMemberId, standup.StandupDate });
    }
}
