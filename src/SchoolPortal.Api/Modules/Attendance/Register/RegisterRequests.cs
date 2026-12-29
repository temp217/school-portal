namespace SchoolPortal.Api.Modules.Attendance;

public sealed record SaveRegisterRequest
{
    public required DateOnly Date { get; init; }

    [Required, MinLength(1), MaxLength(200)]
    public required IReadOnlyList<RegisterMark> Marks { get; init; }
}

public sealed record RegisterMark
{
    public required Guid StudentId { get; init; }
    public required AttendanceStatus Status { get; init; }

    [StringLength(200)]
    public string? Reason { get; init; }
}

public sealed record ConfirmRegisterRequest
{
    public required DateOnly Date { get; init; }
}
