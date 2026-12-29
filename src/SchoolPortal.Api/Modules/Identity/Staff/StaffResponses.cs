namespace SchoolPortal.Api.Modules.Identity;

public sealed record StaffResponse(Guid MemberId, Guid UserId, string FullName, string Phone, SchoolRole Role);

public sealed record AuditLogResponse(
    Guid Id, DateTimeOffset At, string? UserName, string Action, string Record, string? Details);
