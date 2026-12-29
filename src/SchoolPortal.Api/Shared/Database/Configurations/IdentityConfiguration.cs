using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SchoolPortal.Api.Modules.Identity;

namespace SchoolPortal.Api.Shared.Database.Configurations;

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> user)
    {
        user.Property(x => x.Phone).HasMaxLength(20);
        user.Property(x => x.PasswordHash).HasMaxLength(500);
        user.HasIndex(x => x.Phone).IsUnique();
    }
}

public class SchoolMemberConfiguration : IEntityTypeConfiguration<SchoolMember>
{
    public const string OneTeacherSchool = "IX_SchoolMembers_OneTeacherSchool";

    public void Configure(EntityTypeBuilder<SchoolMember> member)
    {
        member.HasIndex(x => new { x.SchoolId, x.UserId, x.Role }).IsUnique();

        // A teacher works in one school. They can still be a parent in another.
        member.HasIndex(x => x.UserId, OneTeacherSchool).IsUnique()
            .HasFilter("\"Role\" = 'Teacher' AND \"Status\" <> 'Removed'");
        member.HasIndex(x => x.UserId);
    }
}

public class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> token)
    {
        token.HasIndex(x => x.TokenHash).IsUnique();
        token.HasIndex(x => x.SessionId);
    }
}

public class InviteConfiguration : IEntityTypeConfiguration<Invite>
{
    public void Configure(EntityTypeBuilder<Invite> invite)
    {
        invite.Property(x => x.Phone).HasMaxLength(20);
        invite.HasIndex(x => x.CodeHash).IsUnique();
        invite.HasIndex(x => new { x.SchoolId, x.Phone });
    }
}

public class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> log)
    {
        log.Property(x => x.Details).HasMaxLength(4000);
        log.HasIndex(x => new { x.SchoolId, x.CreatedAt });
    }
}
