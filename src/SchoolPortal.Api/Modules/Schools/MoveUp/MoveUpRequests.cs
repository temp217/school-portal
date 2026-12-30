namespace SchoolPortal.Api.Modules.Schools;

public sealed record MoveUpRequest : IValidatableObject
{
    /// <summary>The next class. Leave it out only when the pupils have finished school.</summary>
    [ExistsInSchool<SchoolClass>]
    public Guid? ToClassId { get; init; }

    /// <summary>True for the last class of the school. It is asked for, so a forgotten class id cannot do this.</summary>
    public bool Finished { get; init; }

    /// <summary>The pupils who stay in the same class for another year.</summary>
    [Required, MaxLength(200)]
    public required IReadOnlyList<Guid> RepeatingIds { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (Finished == ToClassId is not null)
            yield return new ValidationResult("Choose the next class, or say that the pupils have finished school.",
                [nameof(ToClassId)]);
    }
}
