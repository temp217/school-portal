namespace SchoolPortal.Api.Modules.Schools;

public sealed record SaveClassRequest
{
    /// <summary>Such as Primary 5.</summary>
    [Required, StringLength(200)]
    public required string Name { get; init; }

    /// <summary>A, B or C. Leave it out when the class has no arms.</summary>
    [StringLength(20)]
    public string? Arm { get; init; }
}

public sealed record AssignTeacherRequest
{
    /// <summary>The user id of an active teacher.</summary>
    public required Guid TeacherId { get; init; }

    /// <summary>Leave it out for the class teacher, who handles every subject.</summary>
    [ExistsInSchool<Subject>]
    public Guid? SubjectId { get; init; }
}

public sealed record ChooseSubjectsRequest
{
    /// <summary>All the subjects of the class. An empty list means every subject of the school.</summary>
    [Required, MaxLength(40)]
    public required IReadOnlyList<Guid> SubjectIds { get; init; }
}

public sealed record EnrolRequest
{
    [Required, MinLength(1), MaxLength(200)]
    public required IReadOnlyList<Guid> StudentIds { get; init; }
}
