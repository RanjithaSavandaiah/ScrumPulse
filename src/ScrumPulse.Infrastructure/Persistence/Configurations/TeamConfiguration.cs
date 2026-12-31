namespace ScrumPulse.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ScrumPulse.Domain.Entities;

public class TeamConfiguration : IEntityTypeConfiguration<Team>
{
    public void Configure(EntityTypeBuilder<Team> builder)
    {
        builder.HasKey(team => team.Id);

        builder.Property(team => team.Name)
            .IsRequired()
            .HasMaxLength(150);

        builder.Property(team => team.Slug)
            .IsRequired()
            .HasMaxLength(80);

        builder.Property(team => team.JoinCode)
            .IsRequired()
            .HasMaxLength(20);

        builder.HasIndex(team => team.Slug).IsUnique();
        builder.HasIndex(team => team.JoinCode).IsUnique();
        builder.HasIndex(team => team.IsActive);
    }
}
