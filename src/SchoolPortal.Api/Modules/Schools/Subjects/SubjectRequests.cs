namespace SchoolPortal.Api.Modules.Schools;

public sealed record SaveSubjectRequest
{
    // The name is also the name of an Excel sheet, which cannot contain these characters.
    [Required, StringLength(31), RegularExpression(@"^[^\[\]:*?/\\']+$",
        ErrorMessage = @"A subject name cannot contain [ ] : * ? / \ or an apostrophe.")]
    public required string Name { get; init; }
}
