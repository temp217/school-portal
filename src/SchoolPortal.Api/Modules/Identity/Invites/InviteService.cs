using Npgsql;

namespace SchoolPortal.Api.Modules.Identity;

/// <summary>Makes invites and accepts them.</summary>
public sealed class InviteService(
    AppDbContext db, SchoolDatabase schools, SessionService sessions, Secrets secrets, SchoolClock clock)
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(7);

    /// <summary>
    /// Gives the invite a new code, so an older code stops working. The code is returned here once
    /// and cannot be read again. The caller saves the change.
    /// </summary>
    public InviteCodeResponse GiveCode(Invite invite)
    {
        var code = Secrets.NewInviteCode();
        invite.CodeHash = secrets.Hash(code);
        invite.ExpiresAt = clock.Now + Lifetime;
        return new InviteCodeResponse(invite.Id, code, invite.ExpiresAt);
    }

    public async Task<AcceptInviteOutcome> Accept(AcceptInviteRequest request, CancellationToken stop)
    {
        // One of the two places that skip the school filter, agreed with the owner: the person has no
        // login yet, and this returns only the one invite with this code and phone number.
        var hash = secrets.Hash(request.Code);
        var found = await db.Invites.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.CodeHash == hash && row.Phone == request.Phone)
            .Select(row => new { row.Id, row.SchoolId }).SingleOrDefaultAsync(stop);
        if (found is null)
            return new InviteNotValid();

        await using var school = schools.Open(found.SchoolId);
        await using var transaction = await school.Database.BeginTransactionAsync(stop);

        // Only one request can accept it, even when two arrive together.
        var now = clock.Now;
        var accepted = await school.Invites
            .Where(row => row.Id == found.Id && row.CodeHash == hash && row.AcceptedAt == null
                && row.CancelledAt == null && row.ExpiresAt > now)
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.AcceptedAt, now), stop);
        if (accepted == 0)
            return new InviteNotValid();

        var invite = await school.Invites.AsNoTracking().SingleAsync(row => row.Id == found.Id, stop);
        var user = await school.Users.SingleOrDefaultAsync(row => row.Phone == invite.Phone, stop);
        if (user is null)
            school.Users.Add(user = new User { FullName = invite.FullName, Phone = invite.Phone });

        // An invite must not be a way to take over a login that already exists.
        if (user.PasswordHash is null)
            user.PasswordHash = Passwords.Hash(request.Password);
        else if (!Passwords.IsCorrect(user, request.Password) || user.TemporaryPasswordUntil <= now)
            return new WrongPassword();

        await AddMember(school, user, invite, stop);
        if (invite is { Role: SchoolRole.Parent, StudentId: { } studentId })
            await LinkChild(school, user, invite, studentId, stop);

        try
        {
            await school.SaveChangesAsync(stop);
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException
            { ConstraintName: Shared.Database.Configurations.SchoolMemberConfiguration.OneTeacherSchool })
        {
            return new TeachesElsewhere();
        }
        await transaction.CommitAsync(stop);
        return new InviteAccepted(await sessions.Start(user.Id, invite.SchoolId, stop));
    }

    private static async Task AddMember(AppDbContext school, User user, Invite invite, CancellationToken stop)
    {
        var member = await school.SchoolMembers.SingleOrDefaultAsync(
            row => row.UserId == user.Id && row.Role == invite.Role, stop);
        if (member is null)
            school.SchoolMembers.Add(member = new SchoolMember
            {
                UserId = user.Id, Role = invite.Role, AddedById = invite.InvitedById
            });
        member.Status = MemberStatus.Active;
    }

    private static async Task LinkChild(
        AppDbContext school, User parent, Invite invite, Guid studentId, CancellationToken stop)
    {
        if (await school.StudentParents.AnyAsync(
            row => row.StudentId == studentId && row.ParentId == parent.Id, stop))
            return;

        var link = new StudentParent
        {
            StudentId = studentId, ParentId = parent.Id, AddedById = invite.InvitedById,
            Relationship = invite.Relationship ?? Relationship.Guardian, CanPickUp = invite.CanPickUp
        };
        school.StudentParents.Add(link);
        school.Audit(parent.Id, "ParentLinked", $"StudentParents/{link.Id}");
    }
}
