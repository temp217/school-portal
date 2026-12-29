namespace SchoolPortal.Api.Modules.Attendance;

public sealed record ScanRequest
{
    /// <summary>The code read from the ID card.</summary>
    [Required, StringLength(64)]
    public required string CardCode { get; init; }

    public required ScanDirection Direction { get; init; }
}
