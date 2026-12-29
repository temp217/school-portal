namespace SchoolPortal.Api.Modules.Identity;

public sealed record AcceptInviteRequest
{
    [Required, StringLength(20)]
    public required string Code { get; init; }

    [Required, InternationalPhone]
    public required string Phone { get; init; }

    /// <summary>A new password, or the current one if this phone number already has a login.</summary>
    [Required, StringLength(100, MinimumLength = 8)]
    public required string Password { get; init; }
}

public sealed record InviteStaffRequest : IValidatableObject
{
    [Required, StringLength(200)]
    public required string FullName { get; init; }

    [Required, InternationalPhone]
    public required string Phone { get; init; }

    public required SchoolRole Role { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (Role is SchoolRole.Proprietor or SchoolRole.Parent)
            yield return new ValidationResult("Choose Head, Teacher, Office or Gate.", [nameof(Role)]);
    }
}

/// <summary>The one correction that is allowed. Relationship and CanPickUp are for parents only.</summary>
public sealed record EditInviteRequest
{
    [Required, StringLength(200)]
    public required string FullName { get; init; }

    [Required, InternationalPhone]
    public required string Phone { get; init; }

    public Relationship? Relationship { get; init; }
    public bool? CanPickUp { get; init; }
}
