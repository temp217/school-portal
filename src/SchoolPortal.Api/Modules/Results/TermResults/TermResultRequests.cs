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

    /// <summary>Out of 60.</summary>
    [Range(0, 60)]
    public required decimal Score { get; init; }
}

public sealed record ResultCommentRequest
{
    [Required, StringLength(1000)]
    public required string Comment { get; init; }
}
