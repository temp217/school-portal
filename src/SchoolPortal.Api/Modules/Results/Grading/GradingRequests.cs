namespace SchoolPortal.Api.Modules.Results;

public sealed record SaveGradingRequest : IValidatableObject
{
    /// <summary>What the tests count for. The exam counts for the rest of the 100.</summary>
    [Range(10, 90)]
    public required int TestPart { get; init; }

    [Required, MinLength(2), MaxLength(15)]
    public required IReadOnlyList<GradeRequest> Grades { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (Grades.DistinctBy(row => row.Grade.Trim(), StringComparer.OrdinalIgnoreCase).Count() != Grades.Count)
            yield return new ValidationResult("A grade is in the list twice.", [nameof(Grades)]);
        if (Grades.DistinctBy(row => row.From).Count() != Grades.Count)
            yield return new ValidationResult("Two grades start from the same total.", [nameof(Grades)]);
        // Otherwise a low total would have no grade.
        if (Grades.All(row => row.From != 0))
            yield return new ValidationResult("The lowest grade must start from 0.", [nameof(Grades)]);
    }
}

public sealed record GradeRequest
{
    /// <summary>Such as A or B2.</summary>
    [Required, StringLength(5)]
    public required string Grade { get; init; }

    /// <summary>The lowest total that gets this grade.</summary>
    [Range(0, 100)]
    public required int From { get; init; }
}
