namespace SchoolPortal.Api.Modules.Schools;

/// <summary>No Subjects means that the class does every subject of the school.</summary>
public sealed record ClassResponse(
    Guid Id, string Name, string Arm, IReadOnlyList<ClassTeacherResponse> Teachers,
    IReadOnlyList<SubjectResponse> Subjects);

/// <summary>SubjectId is empty for the class teacher.</summary>
public sealed record ClassTeacherResponse(
    Guid Id, Guid TeacherId, string TeacherName, Guid? SubjectId, string? SubjectName);
