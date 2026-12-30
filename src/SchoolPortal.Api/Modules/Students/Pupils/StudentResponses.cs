namespace SchoolPortal.Api.Modules.Students;

/// <summary>CardCode is only filled in for staff, because it opens the gate record for the child.</summary>
public sealed record StudentResponse(
    Guid Id, string AdmissionNo, string FirstName, string LastName, DateOnly? DateOfBirth, Gender? Gender,
    StudentStatus Status, Guid? ClassId, string? ClassName, string? CardCode);

public sealed record CardCodeResponse(string CardCode);

/// <summary>A pupil who has no class this term. LastClassName is empty for a pupil who never had one.</summary>
public sealed record UnplacedStudentResponse(
    Guid Id, string AdmissionNo, string FirstName, string LastName, string? LastClassName, bool WasInThisClass);
