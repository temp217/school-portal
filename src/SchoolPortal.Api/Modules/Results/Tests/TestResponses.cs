namespace SchoolPortal.Api.Modules.Results;

public sealed record TestResponse(
    Guid Id, Guid SubjectId, string Subject, string Title, decimal MaxScore, DateTimeOffset AddedAt,
    IReadOnlyList<TestScoreResponse> Scores, bool ParentsCanSee);

public sealed record TestScoreResponse(Guid StudentId, string StudentName, decimal Score, string? Comment);

public sealed record ChildScoreResponse(
    Guid TestId, string Subject, string Title, decimal Score, decimal MaxScore, string? Comment, DateTimeOffset AddedAt);
