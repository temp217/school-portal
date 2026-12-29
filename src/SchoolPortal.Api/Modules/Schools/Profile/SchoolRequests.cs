namespace SchoolPortal.Api.Modules.Schools;

public sealed record UpdateSchoolRequest
{
    [Required, StringLength(200)]
    public required string Name { get; init; }

    [StringLength(200)]
    public string? Address { get; init; }
}
