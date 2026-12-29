namespace SchoolPortal.Api.Modules.Attendance;

/// <summary>IsRepeat means the card was read twice within 2 minutes, so nothing new was saved.</summary>
public sealed record ScanResponse(
    Guid ScanId, Guid StudentId, string StudentName, string? ClassName, ScanDirection Direction,
    DateTimeOffset ScannedAt, bool IsRepeat);
