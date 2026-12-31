namespace ScrumPulse.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;

public class TeamLeaveConfiguration : IEntityTypeConfiguration<TeamLeave>
{
    public void Configure(EntityTypeBuilder<TeamLeave> builder)
    {
        builder.HasKey(leave => leave.Id);

        builder.HasOne(leave => leave.TeamMember)
            .WithMany()
            .HasForeignKey(leave => leave.TeamMemberId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(leave => new { leave.TeamMemberId, leave.StartDate, leave.EndDate });
        builder.HasIndex(leave => new { leave.IsApproved, leave.StartDate, leave.EndDate });
        builder.Ignore(leave => leave.TotalDays);

        builder.Property(leave => leave.LeaveType)
            .HasConversion(
                category => category.ToString(),
                value => Parse(value, LeaveCategory.PrivilegeLeave));

        builder.Property(leave => leave.LeaveSlot)
            .HasConversion(
                slot => slot.ToString(),
                value => Parse(value, LeaveSlotType.FullDay));
    }

    // Older rows contain the number.
    private static TEnum Parse<TEnum>(string stored, TEnum fallback) where TEnum : struct, Enum =>
        Enum.TryParse<TEnum>(stored, ignoreCase: true, out var value) && Enum.IsDefined(value) ? value : fallback;
}
