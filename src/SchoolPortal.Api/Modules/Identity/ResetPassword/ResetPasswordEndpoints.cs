namespace SchoolPortal.Api.Modules.Identity;

/// <summary>There is no reset without a login, because a phone number alone does not prove who somebody is.</summary>
public static class ResetPasswordEndpoints
{
    public static void MapResetPassword(this IEndpointRouteBuilder app)
    {
        app.MapPost("/students/{studentId:guid}/parents/{parentId:guid}/reset-password", ForParent)
            .RequireAuthorization(Policies.ChildClassTeacher).WithTags("Parents")
            .WithSummary("Give a parent of your class a temporary password");
        app.MapPost("/staff/{memberId:guid}/reset-password", ForStaff)
            .RequireAuthorization(Policies.Proprietor).WithTags("Staff")
            .WithSummary("Give a staff member a temporary password");
    }

    private static async Task<Results<Ok<TemporaryPasswordResponse>, NotFound, ProblemHttpResult>> ForParent(
        Guid studentId, Guid parentId, AppDbContext db, ResetPasswordService service, ICurrentSchool school,
        ICurrentUser currentUser, CancellationToken stop) =>
        await db.StudentParents.AnyAsync(row => row.StudentId == studentId && row.ParentId == parentId, stop)
            ? Answer(await service.InSchool(parentId, school.SchoolId!.Value, true, currentUser.Id, stop))
            : TypedResults.NotFound();

    private static async Task<Results<Ok<TemporaryPasswordResponse>, NotFound, ProblemHttpResult>> ForStaff(
        Guid memberId, AppDbContext db, ResetPasswordService service, ICurrentSchool school,
        ICurrentUser currentUser, CancellationToken stop) =>
        await db.SchoolMembers.AsNoTracking().SingleOrDefaultAsync(row => row.Id == memberId
            && row.Role != SchoolRole.Parent && row.Status == MemberStatus.Active, stop) is { } member
            ? Answer(await service.InSchool(member.UserId, school.SchoolId!.Value, false, currentUser.Id, stop))
            : TypedResults.NotFound();

    private static Results<Ok<TemporaryPasswordResponse>, NotFound, ProblemHttpResult> Answer(
        ResetPasswordOutcome outcome) => outcome switch
        {
            TemporaryPasswordResponse given => TypedResults.Ok(given),
            InAnotherSchool => Problems.Conflict("This person also belongs to another school, so only the people "
                + "who run School Portal can reset this password."),
            WorksHere => Problems.Conflict("This person also works in the school. The proprietor resets this password."),
            OwnsTheSchool => Problems.Conflict("Only the people who run School Portal can reset a proprietor's password."),
        };
}
