using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SchoolPortal.Api.Modules.Attendance;

namespace SchoolPortal.Api.Shared.Database.Configurations;

public class GateScanConfiguration : IEntityTypeConfiguration<GateScan>
{
    public void Configure(EntityTypeBuilder<GateScan> scan)
    {
        scan.HasIndex(x => new { x.StudentId, x.ScannedAt });
        scan.HasIndex(x => new { x.SchoolId, x.ScannedAt });
    }
}

public class AttendanceRecordConfiguration : IEntityTypeConfiguration<AttendanceRecord>
{
    public void Configure(EntityTypeBuilder<AttendanceRecord> record)
    {
        record.HasIndex(x => new { x.StudentId, x.Date }).IsUnique();
        record.HasIndex(x => new { x.ClassId, x.Date });
    }
}

public class RegisterConfirmationConfiguration : IEntityTypeConfiguration<RegisterConfirmation>
{
    public void Configure(EntityTypeBuilder<RegisterConfirmation> confirmation) =>
        // Confirming twice must not send the absence alerts twice.
        confirmation.HasIndex(x => new { x.ClassId, x.Date }).IsUnique();
}
