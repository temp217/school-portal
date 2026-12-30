namespace SchoolPortal.Api.Modules.Schools;

/// <summary>LastTerm is where the pupils come from, such as 2025/2026 Third.</summary>
public sealed record MoveUpListResponse(string LastTerm, IReadOnlyList<MoveUpPupilResponse> Pupils);

/// <summary>NewClassName is empty until the pupil has a class this term.</summary>
public sealed record MoveUpPupilResponse(
    Guid Id, string AdmissionNo, string FirstName, string LastName, string? NewClassName);

/// <summary>Skipped are the pupils who had a class this term already. They stay there.</summary>
public sealed record MovedUpResponse(int Moved, int Repeating, int Finished, int Skipped);
