namespace SchoolPortal.Api.Modules.Schools;

public sealed record CreateTermRequest : IValidatableObject
{
    [Required, RegularExpression("^[0-9]{4}/[0-9]{4}$", ErrorMessage = "Use the format 2026/2027.")]
    public required string Session { get; init; }

    public required TermName Name { get; init; }
    public required DateOnly StartsOn { get; init; }
    public required DateOnly EndsOn { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (EndsOn <= StartsOn)
            yield return new ValidationResult("The term must end after it starts.", [nameof(EndsOn)]);
    }
}
