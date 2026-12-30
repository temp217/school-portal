namespace SchoolPortal.Api.Modules.Results;

public sealed record ExamScore(Guid SubjectId, Guid StudentId, decimal Score);

/// <summary>What the class teacher wrote about a pupil. An empty comment, or a trait that is not there, changes nothing.</summary>
public sealed record PupilNote(Guid StudentId, IReadOnlyList<BehaviourResponse> Ratings, string? Comment);

public sealed record ExamScoresSet;

public sealed record PupilNotInClass;

/// <summary>The head has approved the results.</summary>
public sealed record ResultsLocked;

/// <summary>Highest is what the exam counts for in this school.</summary>
public sealed record ScoreAboveMaximum(int Highest);

public union SetExamScoresOutcome(ExamScoresSet, PupilNotInClass, ResultsLocked, ScoreAboveMaximum);
