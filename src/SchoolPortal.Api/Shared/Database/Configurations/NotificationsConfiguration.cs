using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SchoolPortal.Api.Modules.Notifications;

namespace SchoolPortal.Api.Shared.Database.Configurations;

public class NoticeConfiguration : IEntityTypeConfiguration<Notice>
{
    public void Configure(EntityTypeBuilder<Notice> notice)
    {
        notice.Property(x => x.Body).HasMaxLength(4000);
        notice.HasIndex(x => new { x.SchoolId, x.CreatedAt });
    }
}

public class NoticeReplyConfiguration : IEntityTypeConfiguration<NoticeReply>
{
    public void Configure(EntityTypeBuilder<NoticeReply> reply) =>
        // One answer per child. A second answer changes the first.
        reply.HasIndex(x => new { x.NoticeId, x.StudentId }).IsUnique();
}

public class AlertConfiguration : IEntityTypeConfiguration<Alert>
{
    public void Configure(EntityTypeBuilder<Alert> alert)
    {
        alert.Property(x => x.Body).HasMaxLength(1000);
        alert.Property(x => x.LastError).HasMaxLength(1000);
        alert.HasIndex(x => new { x.ParentId, x.CreatedAt });

        // Lets the background sender find waiting alerts quickly.
        alert.HasIndex(x => new { x.SchoolId, x.Status, x.NextAttemptAt });
    }
}

public class DeviceConfiguration : IEntityTypeConfiguration<Device>
{
    public void Configure(EntityTypeBuilder<Device> device)
    {
        device.Property(x => x.PushToken).HasMaxLength(500);
        device.HasIndex(x => x.PushToken).IsUnique();
    }
}
