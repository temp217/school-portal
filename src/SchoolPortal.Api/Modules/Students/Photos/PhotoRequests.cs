namespace SchoolPortal.Api.Modules.Students;

public sealed record UpdatePhotoRequest
{
    [StringLength(200)]
    public string? Caption { get; init; }

    /// <summary>Parents cannot see a hidden photo.</summary>
    public required bool IsHidden { get; init; }

    /// <summary>Show this one beside the pupil's name.</summary>
    public required bool IsMain { get; init; }
}
