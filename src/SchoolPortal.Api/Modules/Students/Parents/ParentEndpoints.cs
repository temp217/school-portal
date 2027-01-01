namespace SchoolPortal.Api.Modules.Students;

public static class ParentEndpoints
{
    public static void MapParents(this IEndpointRouteBuilder app)
    {
        var tagged = app.MapGroup("").WithTags("Parents");
        tagged.MapPost("/parents", Add).RequireAuthorization(Policies.Teacher)
            .WithSummary("Invite a parent to a child in your class. They are linked when they accept");

        var parents = tagged.MapGroup("/students/{studentId:guid}");
        parents.MapGet("/parents", List).RequireAuthorization(Policies.ChildStaff)
            .WithSummary("The parents linked to a child");
        parents.MapPut("/parents/{parentId:guid}", Update).RequireAuthorization(Policies.ChildClassTeacher)
            .WithSummary("Change the relationship, or who may pick the child up");
        parents.MapDelete("/parents/{parentId:guid}", Remove).RequireAuthorization(Policies.ChildClassTeacher)
            .WithSummary("Unlink a parent. They stop seeing the child at once");
        parents.MapGet("/consent", MyConsent).RequireAuthorization(Policies.ChildParent)
            .WithSummary("When you agreed to the school using this child's data. Empty if you have not");
        parents.MapPost("/consent", Consent).RequireAuthorization(Policies.ChildParent)
            .WithSummary("The parent agrees to the school using this child's data");
    }

    private static async Task<Ok<InviteCodeResponse>> Add(
        AddParentRequest request, AppDbContext db, InviteService invites, ICurrentUser currentUser,
        CancellationToken stop)
    {
        var invite = new Invite
        {
            FullName = request.FullName, Phone = request.Phone, Role = SchoolRole.Parent,
            StudentId = request.StudentId, Relationship = request.Relationship, CanPickUp = request.CanPickUp,
            InvitedById = currentUser.Id, CodeHash = ""
        };
        var code = invites.GiveCode(invite);
        db.Invites.Add(invite);
        db.Audit(currentUser.Id, "ParentInvited", $"Invites/{invite.Id}", $"Student {request.StudentId}");
        await db.SaveChangesAsync(stop);
        return TypedResults.Ok(code);
    }

    private static async Task<Ok<List<ParentResponse>>> List(
        Guid studentId, AppDbContext db, CancellationToken stop) =>
        TypedResults.Ok(await db.StudentParents.Where(link => link.StudentId == studentId)
            .OrderBy(link => link.Parent.FullName)
            .Select(link => new ParentResponse(link.ParentId, link.Parent.FullName, link.Parent.Phone,
                link.Relationship, link.CanPickUp, link.ConsentAt)).ToListAsync(stop));

    private static async Task<Results<NoContent, NotFound>> Update(
        Guid studentId, Guid parentId, UpdateParentLinkRequest request, AppDbContext db,
        ICurrentUser currentUser, CancellationToken stop)
    {
        if (await Find(db, studentId, parentId, stop) is not { } link)
            return TypedResults.NotFound();

        db.Audit(currentUser.Id, "ParentLinkChanged", $"StudentParents/{link.Id}",
            $"{link.Relationship}, can pick up: {link.CanPickUp} -> {request.Relationship}, can pick up: {request.CanPickUp}");
        link.Relationship = request.Relationship;
        link.CanPickUp = request.CanPickUp;
        await db.SaveChangesAsync(stop);
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, NotFound>> Remove(
        Guid studentId, Guid parentId, AppDbContext db, ICurrentUser currentUser, CancellationToken stop)
    {
        if (await Find(db, studentId, parentId, stop) is not { } link)
            return TypedResults.NotFound();

        db.StudentParents.Remove(link);
        db.Audit(currentUser.Id, "ParentUnlinked", $"StudentParents/{link.Id}",
            $"Student {studentId}, parent {parentId}");
        await db.SaveChangesAsync(stop);
        return TypedResults.NoContent();
    }

    private static async Task<Ok<ConsentResponse>> MyConsent(
        Guid studentId, AppDbContext db, ICurrentUser currentUser, CancellationToken stop) =>
        TypedResults.Ok(await db.StudentParents
            .Where(link => link.StudentId == studentId && link.ParentId == currentUser.Id)
            .Select(link => new ConsentResponse(link.ConsentAt)).SingleAsync(stop));

    private static async Task<NoContent> Consent(
        Guid studentId, AppDbContext db, ICurrentUser currentUser, SchoolClock clock, CancellationToken stop)
    {
        var link = await db.StudentParents.SingleAsync(
            row => row.StudentId == studentId && row.ParentId == currentUser.Id, stop);
        if (link.ConsentAt is null)
        {
            link.ConsentAt = clock.Now;
            db.Audit(currentUser.Id, "ConsentGiven", $"StudentParents/{link.Id}");
            await db.SaveChangesAsync(stop);
        }
        return TypedResults.NoContent();
    }

    private static Task<StudentParent?> Find(
        AppDbContext db, Guid studentId, Guid parentId, CancellationToken stop) =>
        db.StudentParents.SingleOrDefaultAsync(
            row => row.StudentId == studentId && row.ParentId == parentId, stop);
}
