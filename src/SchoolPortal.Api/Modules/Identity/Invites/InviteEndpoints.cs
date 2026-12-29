namespace SchoolPortal.Api.Modules.Identity;

public static class InviteEndpoints
{
    public static void MapInvites(this IEndpointRouteBuilder app)
    {
        app.MapPost("/auth/accept-invite", Accept).AllowAnonymous().RequireRateLimiting(RateLimits.PerAddress)
            .WithTags("Login").WithSummary("Accept an invite. Sets the password for a new person");

        var invites = app.MapGroup("/invites").WithTags("Invites");
        invites.MapPost("/staff", InviteStaff).RequireAuthorization(Policies.Proprietor)
            .WithSummary("Invite the head, a teacher, office or gate staff");
        invites.MapGet("/", List).RequireAuthorization(Policies.Staff)
            .WithSummary("The invites you sent. The proprietor and head see all of them");
        invites.MapPut("/{inviteId:guid}", Edit).RequireAuthorization(Policies.Staff)
            .WithSummary("Correct your invite, one time only. Makes a new code");
        invites.MapDelete("/{inviteId:guid}", Cancel).RequireAuthorization(Policies.Staff)
            .WithSummary("Cancel your invite");
    }

    private static async Task<Results<Ok<SessionResponse>, ProblemHttpResult>> Accept(
        AcceptInviteRequest request, InviteService invites, PhoneLimiter limiter, CancellationToken stop)
    {
        if (limiter.IsBlocked(request.Phone))
            return Problems.TooManyTries();

        return await invites.Accept(request, stop) switch
        {
            InviteAccepted accepted => TypedResults.Ok(accepted.Session),
            InviteNotValid => Problems.BadRequest("This code is wrong, used or expired. Ask the school for a new one."),
            WrongPassword => Problems.Unauthorized(
                "This phone number already has a login. Use its current password."),
            TeachesElsewhere => Problems.Conflict(
                "You are already a teacher in another school. That school must remove you first."),
        };
    }

    private static async Task<Ok<InviteCodeResponse>> InviteStaff(
        InviteStaffRequest request, AppDbContext db, InviteService invites, ICurrentUser currentUser,
        CancellationToken stop)
    {
        var invite = new Invite
        {
            FullName = request.FullName, Phone = request.Phone, Role = request.Role,
            InvitedById = currentUser.Id, CodeHash = ""
        };
        var code = invites.GiveCode(invite);
        db.Invites.Add(invite);
        await db.SaveChangesAsync(stop);
        return TypedResults.Ok(code);
    }

    private static async Task<Ok<List<InviteResponse>>> List(
        AppDbContext db, ICurrentUser currentUser, SchoolAccess access, SchoolClock clock, CancellationToken stop)
    {
        var seesAll = await access.HasRole(SchoolAccess.Managers);
        var now = clock.Now;
        return TypedResults.Ok(await db.Invites
            .Where(row => seesAll || row.InvitedById == currentUser.Id)
            .OrderByDescending(row => row.CreatedAt).Take(200)
            .Select(row => new InviteResponse(row.Id, row.FullName, row.Phone, row.Role, row.StudentId,
                row.Student == null ? null : row.Student.FirstName + " " + row.Student.LastName,
                row.AcceptedAt != null ? InviteState.Accepted
                    : row.CancelledAt != null ? InviteState.Cancelled
                    : row.ExpiresAt <= now ? InviteState.Expired : InviteState.Waiting,
                row.AcceptedAt == null && row.CancelledAt == null && row.EditedAt == null
                    && row.InvitedById == currentUser.Id,
                row.ExpiresAt))
            .ToListAsync(stop));
    }

    private static async Task<Results<Ok<InviteCodeResponse>, NotFound, ProblemHttpResult>> Edit(
        Guid inviteId, EditInviteRequest request, AppDbContext db, InviteService invites, SchoolAccess access,
        ICurrentUser currentUser, SchoolClock clock, CancellationToken stop)
    {
        // The row is locked so that two edits, or an edit and an accept, cannot both succeed.
        await using var transaction = await db.Database.BeginTransactionAsync(stop);
        await db.Database.ExecuteSqlAsync($"""SELECT 1 FROM "Invites" WHERE "Id" = {inviteId} FOR UPDATE""", stop);
        var invite = await db.Invites.SingleOrDefaultAsync(
            row => row.Id == inviteId && row.InvitedById == currentUser.Id, stop);
        if (invite is null)
            return TypedResults.NotFound();
        if (invite.AcceptedAt is not null || invite.CancelledAt is not null)
            return Problems.Conflict("This invite was already accepted or cancelled.");
        if (invite.EditedAt is not null)
            return Problems.Conflict("An invite can be edited only once. Cancel it and send a new one.");
        // The teacher may have changed class since sending it.
        if (invite.StudentId is { } studentId && !await access.IsClassTeacherOf(studentId))
            return Problems.Conflict("This child is no longer in your class.");

        invite.FullName = request.FullName;
        invite.Phone = request.Phone;
        invite.EditedAt = clock.Now;
        if (invite.Role == SchoolRole.Parent)
        {
            invite.Relationship = request.Relationship ?? invite.Relationship;
            invite.CanPickUp = request.CanPickUp ?? invite.CanPickUp;
        }
        var code = invites.GiveCode(invite);
        await db.SaveChangesAsync(stop);
        await transaction.CommitAsync(stop);
        return TypedResults.Ok(code);
    }

    private static async Task<Results<NoContent, NotFound>> Cancel(
        Guid inviteId, AppDbContext db, ICurrentUser currentUser, SchoolAccess access, SchoolClock clock,
        CancellationToken stop)
    {
        var seesAll = await access.HasRole(SchoolAccess.Managers);
        var cancelled = await db.Invites
            .Where(row => row.Id == inviteId && row.AcceptedAt == null && row.CancelledAt == null
                && (seesAll || row.InvitedById == currentUser.Id))
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.CancelledAt, clock.Now), stop);
        return cancelled == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
    }
}
