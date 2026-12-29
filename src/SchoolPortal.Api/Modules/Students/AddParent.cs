using System.ComponentModel.DataAnnotations;
using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SchoolPortal.Api.Modules.Identity;
using SchoolPortal.Api.Shared.Database;
using SchoolPortal.Api.Shared.Security;
using SchoolPortal.Api.Shared.Validation;

namespace SchoolPortal.Api.Modules.Students;

/// <summary>A teacher adds a parent to a child. Every check here runs before the endpoint does.</summary>
public sealed record AddParentRequest : IAsyncValidatableObject
{
    [ExistsInSchool<Student>]
    public required Guid StudentId { get; init; }

    [Required, StringLength(200)]
    public required string FullName { get; init; }

    [Required, RegularExpression(@"^\+[1-9][0-9]{7,14}$",
        ErrorMessage = "Use the international format, such as +2348012345678.")]
    public required string Phone { get; init; }

    // Without this, a number that is not in the enum would be accepted.
    [EnumDataType(typeof(Relationship))]
    public required Relationship Relationship { get; init; }

    public bool CanPickUp { get; init; }
    public bool GetsSms { get; init; } = true;

    // Runs only when the properties above are valid. A phone number that is already registered is
    // not a mistake, because one parent can have several children. Being on this child already is.
    public async IAsyncEnumerable<ValidationResult> ValidateAsync(
        ValidationContext context, [EnumeratorCancellation] CancellationToken stop)
    {
        var db = context.GetRequiredService<AppDbContext>();
        var teacherId = context.GetRequiredService<ICurrentUser>().UserId;

        // Being a teacher is not enough. It must be the class teacher of the child's class this term.
        var isOwnPupil = await db.Enrolments.AnyAsync(enrolment =>
            enrolment.StudentId == StudentId && enrolment.Term.IsCurrent
            && enrolment.Class.Teachers.Any(row => row.TeacherId == teacherId && row.SubjectId == null), stop);
        if (!isOwnPupil)
        {
            yield return new ValidationResult("This child is not in your class.", [nameof(StudentId)]);
            yield break;
        }

        if (await db.StudentParents.AnyAsync(
                link => link.StudentId == StudentId && link.Parent.Phone == Phone, stop))
            yield return new ValidationResult(
                "This phone number is already a parent of this child.", [nameof(Phone)]);
    }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext context) =>
        throw new NotSupportedException("These checks read the database, so they must run async.");
}

/// <summary>The phone number was new, so a login was made. It has no password yet.</summary>
public sealed record ParentCreated(Guid ParentId);

/// <summary>The phone number already had a login, so that person was linked to the child.</summary>
public sealed record ParentLinked(Guid ParentId);

/// <summary>Someone else saved the same parent after our checks passed.</summary>
public sealed record AddedAtSameTime;

/// <summary>Everything that can happen. A new case will not build until the endpoint handles it.</summary>
public union AddParentOutcome(ParentCreated, ParentLinked, AddedAtSameTime);

public sealed record AddParentResponse(Guid ParentId, bool IsNewLogin);

public static class AddParentEndpoint
{
    public static void MapAddParent(this IEndpointRouteBuilder app) =>
        // Authorization runs before validation, so strangers cannot use the checks to look people up.
        app.MapPost("/parents", Handle).RequireAuthorization(Policies.Teacher);

    private static async Task<Results<Ok<AddParentResponse>, ProblemHttpResult>> Handle(
        AddParentRequest request, AppDbContext db, ICurrentUser currentUser, CancellationToken stop) =>
        await AddParent(request, db, currentUser.UserId!.Value, stop) switch
        {
            ParentCreated created => TypedResults.Ok(new AddParentResponse(created.ParentId, true)),
            ParentLinked linked => TypedResults.Ok(new AddParentResponse(linked.ParentId, false)),
            AddedAtSameTime => TypedResults.Problem(
                "Someone else has just added this parent. Try again.", statusCode: 409),
        };

    private static async Task<AddParentOutcome> AddParent(
        AddParentRequest request, AppDbContext db, Guid teacherId, CancellationToken stop)
    {
        var parent = await db.Users.SingleOrDefaultAsync(user => user.Phone == request.Phone, stop);
        var isNew = parent is null;
        if (parent is null)
        {
            parent = new User { FullName = request.FullName, Phone = request.Phone };
            db.Users.Add(parent);
        }

        var member = await db.SchoolMembers.SingleOrDefaultAsync(
            row => row.UserId == parent.Id && row.Role == SchoolRole.Parent, stop);
        if (member is null)
            db.SchoolMembers.Add(new SchoolMember
            {
                UserId = parent.Id, Role = SchoolRole.Parent, AddedById = teacherId
            });
        else if (member.Status == MemberStatus.Removed)
            member.Status = MemberStatus.Invited;

        var link = new StudentParent
        {
            StudentId = request.StudentId,
            ParentId = parent.Id,
            Relationship = request.Relationship,
            CanPickUp = request.CanPickUp,
            GetsSms = request.GetsSms,
            AddedById = teacherId
        };
        db.StudentParents.Add(link);
        db.AuditLogs.Add(new AuditLog
        {
            UserId = teacherId, Action = "ParentAdded", Record = $"StudentParents/{link.Id}"
        });

        try
        {
            await db.SaveChangesAsync(stop);
        }
        // The checks can pass for two requests at once. The unique indexes decide who wins.
        catch (DbUpdateException error) when (error.InnerException
            is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return new AddedAtSameTime();
        }

        return isNew ? new ParentCreated(parent.Id) : new ParentLinked(parent.Id);
    }
}
