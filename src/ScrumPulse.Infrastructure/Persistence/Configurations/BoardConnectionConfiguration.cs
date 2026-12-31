namespace ScrumPulse.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ScrumPulse.Domain.Entities;

public sealed class BoardConnectionConfiguration : IEntityTypeConfiguration<BoardConnection>
{
    public void Configure(EntityTypeBuilder<BoardConnection> builder)
    {
        builder.HasKey(connection => connection.Id);

        builder.Property(connection => connection.OrganizationUrl)
            .IsRequired()
            .HasMaxLength(300);

        builder.Property(connection => connection.ProjectName)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(connection => connection.TeamOrAreaPath)
            .HasMaxLength(400);

        // The encrypted token is longer than the token.
        builder.Property(connection => connection.EncryptedCredential)
            .HasMaxLength(2_000);

        builder.Property(connection => connection.StateMappingJson)
            .HasMaxLength(4_000);

        builder.Property(connection => connection.LastSyncStatus)
            .HasMaxLength(500);

        // Not unique, because deleted rows stay. The service makes sure there is only one.
        builder.HasIndex(connection => connection.TeamId);

        builder.Ignore(connection => connection.HasStoredCredential);
    }
}
