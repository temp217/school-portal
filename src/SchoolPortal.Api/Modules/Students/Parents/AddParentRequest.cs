using System.Runtime.CompilerServices;

namespace SchoolPortal.Api.Modules.Students;

/// <summary>A teacher invites a parent to a child. Every check here runs before the endpoint does.</summary>
public sealed record AddParentRequest : IAsyncValidatableObject
{
    [ExistsInSchool<Student>]
    public required Guid StudentId { get; init; }

    [Required, StringLength(200)]
    public required string FullName { get; init; }

    [Required, InternationalPhone]
    public required string Phone { get; init; }

    public required Relationship Relationship { get; init; }
    public bool CanPickUp { get; init; }

    // Runs only when the properties above are valid. A phone number that is already registered is
    // not a mistake, because one parent can have several children. Being on this child already is.
    public async IAsyncEnumerable<ValidationResult> ValidateAsync(
        ValidationContext context, [EnumeratorCancellation] CancellationToken stop)
    {
        var db = context.GetRequiredService<AppDbContext>();

        // Being a teacher is not enough. It must be the class teacher of the child's class this term.
        if (!await context.GetRequiredService<SchoolAccess>().IsClassTeacherOf(StudentId))
        {
            yield return new ValidationResult("This child is not in your class.", [nameof(StudentId)]);
            yield break;
        }

        if (await db.StudentParents.AnyAsync(
            link => link.StudentId == StudentId && link.Parent.Phone == Phone, stop))
            yield return new ValidationResult(
                "This phone number is already a parent of this child.", [nameof(Phone)]);

        var now = context.GetRequiredService<SchoolClock>().Now;
        if (await db.Invites.AnyAsync(row => row.StudentId == StudentId && row.Phone == Phone
            && row.AcceptedAt == null && row.CancelledAt == null && row.ExpiresAt > now, stop))
            yield return new ValidationResult(
                "This phone number already has an invite for this child.", [nameof(Phone)]);
    }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext context) =>
        throw new NotSupportedException("These checks read the database, so they must run async.");
}
