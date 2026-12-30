namespace SchoolPortal.Api.Modules.Identity;

/// <summary>Gives a person who forgot their password a temporary one, such as HopeSchool30122026.</summary>
public sealed class ResetPasswordService(AppDbContext db, SessionService sessions, SchoolClock clock)
{
    // Short, because anybody in the school can work out what a temporary password looks like.
    private static readonly TimeSpan Lifetime = TimeSpan.FromHours(24);

    /// <summary>
    /// For a class teacher (<paramref name="isParent"/>) or the proprietor. The caller has checked that they may
    /// act on this person in the current school.
    /// </summary>
    public async Task<ResetPasswordOutcome> InSchool(
        Guid userId, Guid schoolId, bool isParent, Guid resetBy, CancellationToken stop)
    {
        var schools = await sessions.SchoolsOf(userId, stop);
        // One login can open two schools, and whoever holds the new password could enter both.
        if (schools.Any(row => row.SchoolId != schoolId))
            return new InAnotherSchool();
        var roles = schools.SelectMany(row => row.Roles).ToList();
        if (roles.Contains(SchoolRole.Proprietor))
            return new OwnsTheSchool();
        if (isParent && roles.Any(role => role != SchoolRole.Parent))
            return new WorksHere();
        return await Give(userId, schoolId, resetBy, stop);
    }

    /// <summary>Saves the new password and ends every login. It checks nothing about who asks.</summary>
    public async Task<TemporaryPasswordResponse> Give(Guid userId, Guid schoolId, Guid? resetBy, CancellationToken stop)
    {
        var user = await db.Users.SingleAsync(row => row.Id == userId, stop);
        var name = await db.Schools.Where(row => row.Id == schoolId).Select(row => row.Name).SingleAsync(stop);
        var answer = new TemporaryPasswordResponse(PasswordFor(name, clock.Today), clock.Now + Lifetime);

        await using var transaction = await db.Database.BeginTransactionAsync(stop);
        user.PasswordHash = Passwords.Hash(answer.Password);
        user.TemporaryPasswordUntil = answer.ExpiresAt;
        db.AuditLogs.Add(new AuditLog
        {
            SchoolId = schoolId, UserId = resetBy, Action = "PasswordReset", Record = $"Users/{userId}",
            Details = resetBy is null ? $"{user.FullName}, by the platform owner" : user.FullName
        });
        await db.SaveChangesAsync(stop);
        await sessions.EndAll(userId, stop);
        await transaction.CommitAsync(stop);
        return answer;
    }

    /// <summary>The school's name with a capital for each word and no spaces, then the day, month and year.</summary>
    public static string PasswordFor(string schoolName, DateOnly today)
    {
        var words = schoolName.Split(' ').Select(word => string.Concat(word.Where(char.IsLetterOrDigit)))
            .Where(word => word != "").Select(word => char.ToUpperInvariant(word[0]) + word[1..].ToLowerInvariant());
        var name = string.Concat(words);
        return $"{(name == "" ? "School" : name[..Math.Min(name.Length, 40)])}{today:ddMMyyyy}";
    }
}
