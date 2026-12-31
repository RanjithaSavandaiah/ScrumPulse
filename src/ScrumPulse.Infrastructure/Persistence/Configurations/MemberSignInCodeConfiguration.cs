namespace ScrumPulse.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ScrumPulse.Domain.Entities;

public sealed class MemberSignInCodeConfiguration : IEntityTypeConfiguration<MemberSignInCode>
{
    public void Configure(EntityTypeBuilder<MemberSignInCode> builder)
    {
        builder.HasKey(code => code.Id);

        builder.Property(code => code.CodeHash)
            .IsRequired()
            .HasMaxLength(64);

        builder.HasOne<TeamMember>()
            .WithMany()
            .HasForeignKey(code => code.TeamMemberId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(code => code.CodeHash);
    }
}
