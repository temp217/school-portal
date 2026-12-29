namespace SchoolPortal.Api.Modules.Identity;

public sealed record LoginRequest
{
    [Required, InternationalPhone]
    public required string Phone { get; init; }

    [Required, StringLength(100)]
    public required string Password { get; init; }
}

public sealed record ChooseSchoolRequest
{
    public required Guid SchoolId { get; init; }
}

public sealed record RefreshRequest
{
    [Required, StringLength(100)]
    public required string RefreshToken { get; init; }
}

public sealed record ChangePasswordRequest
{
    [Required, StringLength(100)]
    public required string CurrentPassword { get; init; }

    [Required, StringLength(100, MinimumLength = 8)]
    public required string NewPassword { get; init; }
}
