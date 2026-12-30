namespace SchoolPortal.Api.Modules.Results;

/// <summary>A test whose scores the teacher types in, instead of uploading them.</summary>
public sealed record AddTestRequest : IValidatableObject
{
    [ExistsInSchool<Subject>]
    public required Guid SubjectId { get; init; }

    [Required, StringLength(200)]
    public required string Title { get; init; }

    [Range(1, 1000)]
    public required decimal MaxScore { get; init; }

    [Required, MinLength(1), MaxLength(200)]
    public required IReadOnlyList<ScoreEntry> Scores { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (Scores.Any(entry => entry.Score > MaxScore))
            yield return new ValidationResult("A score is above the maximum.", [nameof(Scores)]);
        if (Scores.DistinctBy(entry => entry.StudentId).Count() != Scores.Count)
            yield return new ValidationResult("A pupil is in the list twice.", [nameof(Scores)]);
    }
}

/// <summary>Every subject that has a test with this title is shown or hidden together.</summary>
public sealed record TestTitleRequest
{
    [Required, StringLength(200)]
    public required string Title { get; init; }
}

public sealed record ScoreEntry
{
    public required Guid StudentId { get; init; }

    [Range(0, 1000)]
    public required decimal Score { get; init; }

    [StringLength(500)]
    public string? Comment { get; init; }
}

public sealed record ChangeScoreRequest
{
    [Range(0, 1000)]
    public required decimal Score { get; init; }

    [StringLength(500)]
    public string? Comment { get; init; }
}
