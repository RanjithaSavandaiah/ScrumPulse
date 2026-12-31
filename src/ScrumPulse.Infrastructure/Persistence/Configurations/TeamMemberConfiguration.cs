namespace ScrumPulse.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ScrumPulse.Domain.Entities;

public class TeamMemberConfiguration : IEntityTypeConfiguration<TeamMember>
{
    public void Configure(EntityTypeBuilder<TeamMember> builder)
    {
        builder.HasKey(member => member.Id);

        builder.Property(member => member.Name)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(member => member.Email)
            .IsRequired()
            .HasMaxLength(200);
    }
}
