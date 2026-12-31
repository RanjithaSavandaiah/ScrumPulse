namespace ScrumPulse.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ScrumPulse.Domain.Entities;

public class PublicHolidayConfiguration : IEntityTypeConfiguration<PublicHoliday>
{
    public void Configure(EntityTypeBuilder<PublicHoliday> builder)
    {
        builder.Property(holiday => holiday.Name).HasMaxLength(100);
        builder.Property(holiday => holiday.Location).HasMaxLength(50);

        // Twice the same day would be deleted once and stay.
        builder.HasIndex(holiday => new { holiday.TeamId, holiday.Date, holiday.Location }).IsUnique();
    }
}
