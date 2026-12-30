namespace SchoolPortal.Api.Modules.Results;

public sealed record ExamScore(Guid SubjectId, Guid StudentId, decimal Score);

public sealed record ExamScoresSet;

public sealed record PupilNotInClass;

/// <summary>The head has approved the results.</summary>
public sealed record ResultsLocked;

public union SetExamScoresOutcome(ExamScoresSet, PupilNotInClass, ResultsLocked);
