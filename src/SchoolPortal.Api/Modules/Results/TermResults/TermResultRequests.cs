namespace SchoolPortal.Api.Modules.Results;

public sealed record SaveExamScoresRequest
{
    [ExistsInSchool<Subject>]
    public required Guid SubjectId { get; init; }

    [Required, MinLength(1), MaxLength(200)]
    public required IReadOnlyList<ExamScoreEntry> Scores { get; init; }
}

public sealed record ExamScoreEntry
{
    public required Guid StudentId { get; init; }

    /// <summary>The school decides the highest score. It is checked when saving.</summary>
    [Range(0, 100)]
    public required decimal Score { get; init; }
}

public sealed record ResultCommentRequest
{
    [Required, StringLength(1000)]
    public required string Comment { get; init; }
}
