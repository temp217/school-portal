namespace SchoolPortal.Api.Modules.Results;

/// <summary>CanChangeSplit is false once this term has exam scores. The grades can always change.</summary>
public sealed record GradingResponse(int TestPart, int ExamPart, IReadOnlyList<GradeStep> Grades, bool CanChangeSplit);
