namespace SchoolPortal.Api.Modules.Schools;

public sealed record ClassResponse(Guid Id, string Name, string Arm, IReadOnlyList<ClassTeacherResponse> Teachers);

/// <summary>SubjectId is empty for the class teacher.</summary>
public sealed record ClassTeacherResponse(
    Guid Id, Guid TeacherId, string TeacherName, Guid? SubjectId, string? SubjectName);
