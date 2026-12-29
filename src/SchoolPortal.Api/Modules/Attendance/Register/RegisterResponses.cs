namespace SchoolPortal.Api.Modules.Attendance;

public sealed record RegisterResponse(
    DateOnly Date, DateTimeOffset? ConfirmedAt, IReadOnlyList<RegisterRowResponse> Pupils);

/// <summary>
/// Status is empty until the teacher marks it. FirstScanIn helps them: it is when the gate first
/// saw the child that day.
/// </summary>
public sealed record RegisterRowResponse(
    Guid StudentId, string StudentName, AttendanceStatus? Status, string? Reason, DateTimeOffset? FirstScanIn);

public sealed record AttendanceDayResponse(DateOnly Date, AttendanceStatus Status, string? Reason);
