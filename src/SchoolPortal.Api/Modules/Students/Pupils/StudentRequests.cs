namespace SchoolPortal.Api.Modules.Students;

public abstract record StudentDetails
{
    [Required, StringLength(40)]
    public required string AdmissionNo { get; init; }

    [Required, StringLength(200)]
    public required string FirstName { get; init; }

    [Required, StringLength(200)]
    public required string LastName { get; init; }

    public DateOnly? DateOfBirth { get; init; }
    public Gender? Gender { get; init; }
}

public sealed record AddStudentRequest : StudentDetails;

public sealed record UpdateStudentRequest : StudentDetails;
