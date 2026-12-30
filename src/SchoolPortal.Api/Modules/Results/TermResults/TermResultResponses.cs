namespace SchoolPortal.Api.Modules.Results;

public enum ResultState { Draft, Approved, Released }

/// <summary>The tests are out of TestPart, and the exam is out of the rest of the 100. ClassName is the pupil's class in
/// that term.</summary>
public sealed record TermResultResponse(
    Guid StudentId, string StudentName, string Term, decimal Average, int TestPart, ResultState State,
    string? TeacherComment, string? HeadComment, IReadOnlyList<ResultLineResponse> Lines, Guid TermId,
    IReadOnlyList<BehaviourResponse> Behaviour, string? ClassName);

/// <summary>Rating is from 1 to 5.</summary>
public sealed record BehaviourResponse(string Trait, int Rating);

/// <summary>ExamScore and Total are empty until the exam score is entered.</summary>
public sealed record ResultLineResponse(
    string Subject, decimal TestTotal, decimal? ExamScore, decimal? Total, string Grade);

/// <summary>The head can approve when Missing is empty.</summary>
public sealed record CalculatedResponse(int Pupils, IReadOnlyList<MissingExamResponse> Missing);

public sealed record MissingExamResponse(string StudentName, string Subject);
