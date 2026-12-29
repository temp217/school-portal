namespace SchoolPortal.Api.Modules.Results;

public enum ResultState { Draft, Approved, Released }

public sealed record TermResultResponse(
    Guid StudentId, string StudentName, string Term, decimal Average, ResultState State,
    string? TeacherComment, string? HeadComment, IReadOnlyList<ResultLineResponse> Lines);

/// <summary>ExamScore and Total are empty until the exam score is entered.</summary>
public sealed record ResultLineResponse(
    string Subject, decimal TestTotal, decimal? ExamScore, decimal? Total, string Grade);

/// <summary>The head can approve when Missing is empty.</summary>
public sealed record CalculatedResponse(int Pupils, IReadOnlyList<MissingExamResponse> Missing);

public sealed record MissingExamResponse(string StudentName, string Subject);
