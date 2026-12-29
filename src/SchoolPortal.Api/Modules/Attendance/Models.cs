using SchoolPortal.Api.Modules.Identity;
using SchoolPortal.Api.Modules.Schools;
using SchoolPortal.Api.Modules.Students;
using SchoolPortal.Api.Shared.Domain;

namespace SchoolPortal.Api.Modules.Attendance;

public enum ScanDirection { In, Out }
public enum AttendanceStatus { Present, Late, Absent }

public class GateScan : SchoolEntity
{
    public Guid StudentId { get; set; }
    public Student Student { get; set; } = null!;
    public ScanDirection Direction { get; set; }
    public DateTimeOffset ScannedAt { get; set; }
    public Guid ScannedById { get; set; }
    public User ScannedBy { get; set; } = null!;
}

/// <summary>One row for one pupil on one day. The table is Attendance.</summary>
public class AttendanceRecord : SchoolEntity
{
    public Guid StudentId { get; set; }
    public Student Student { get; set; } = null!;
    public Guid ClassId { get; set; }
    public SchoolClass Class { get; set; } = null!;
    public DateOnly Date { get; set; }
    public AttendanceStatus Status { get; set; }
    public string? Reason { get; set; }
    public Guid MarkedById { get; set; }
    public User MarkedBy { get; set; } = null!;
}

/// <summary>The teacher has checked the register for this day, so absence alerts may go out.</summary>
public class RegisterConfirmation : SchoolEntity
{
    public Guid ClassId { get; set; }
    public SchoolClass Class { get; set; } = null!;
    public DateOnly Date { get; set; }
    public DateTimeOffset ConfirmedAt { get; set; }
    public Guid ConfirmedById { get; set; }
    public User ConfirmedBy { get; set; } = null!;
}
