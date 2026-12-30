using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace SchoolPortal.Api.Modules.Identity;

/// <summary>Starts, continues and ends logins.</summary>
public sealed class SessionService(AppDbContext db, JwtSettings jwt, Secrets secrets, SchoolClock clock)
{
    public const string SessionClaim = "sid";
    private static readonly TimeSpan AccessLifetime = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan RefreshLifetime = TimeSpan.FromDays(30);

    /// <summary>
    /// Logs a person in. When they belong to one school it is picked for them. The caller must have
    /// checked the password, and that they belong to <paramref name="schoolId"/> if it is given.
    /// </summary>
    public async Task<SessionResponse> Start(Guid userId, Guid? schoolId, CancellationToken stop)
    {
        var schools = await SchoolsOf(userId, stop);
        schoolId ??= schools is [var only] ? only.SchoolId : null;
        return await Issue(userId, schoolId, Guid.NewGuid(), schools, stop);
    }

    public async Task<SessionResponse?> Refresh(string refreshToken, CancellationToken stop)
    {
        var hash = secrets.Hash(refreshToken);
        var token = await db.RefreshTokens.AsNoTracking().SingleOrDefaultAsync(row => row.TokenHash == hash, stop);
        if (token is null || token.ExpiresAt <= clock.Now)
            return null;

        // Only one request can use the token, even when two arrive together.
        var used = await db.RefreshTokens
            .Where(row => row.Id == token.Id && row.UsedAt == null && row.RevokedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.UsedAt, clock.Now), stop);
        if (used == 0)
        {
            await End(token.SessionId, stop);
            return null;
        }

        var schools = await SchoolsOf(token.UserId, stop);
        var schoolId = schools.Any(school => school.SchoolId == token.SchoolId) ? token.SchoolId : null;
        return await Issue(token.UserId, schoolId, token.SessionId, schools, stop);
    }

    public Task End(Guid sessionId, CancellationToken stop) =>
        Revoke(db.RefreshTokens.Where(row => row.SessionId == sessionId), stop);

    public Task EndAll(Guid userId, CancellationToken stop) =>
        Revoke(db.RefreshTokens.Where(row => row.UserId == userId), stop);

    /// <summary>
    /// The schools a person can enter. This is one of the two places that skip the school filter,
    /// agreed with the owner: no school is picked yet, and it returns only this person's own rows.
    /// </summary>
    public async Task<List<MySchoolResponse>> SchoolsOf(Guid userId, CancellationToken stop)
    {
        var rows = await db.SchoolMembers.IgnoreQueryFilters().AsNoTracking()
            .Where(member => member.UserId == userId && member.Status == MemberStatus.Active
                && member.School.Status == SchoolStatus.Active)
            .Select(member => new { member.SchoolId, member.School.Name, member.Role }).ToListAsync(stop);
        return [.. rows.GroupBy(row => (row.SchoolId, row.Name))
            .Select(group => new MySchoolResponse(group.Key.SchoolId, group.Key.Name,
                [.. group.Select(row => row.Role).Order()]))
            .OrderBy(school => school.Name)];
    }

    private Task Revoke(IQueryable<RefreshToken> tokens, CancellationToken stop) =>
        tokens.Where(row => row.RevokedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.RevokedAt, clock.Now), stop);

    private async Task<SessionResponse> Issue(
        Guid userId, Guid? schoolId, Guid sessionId, List<MySchoolResponse> schools, CancellationToken stop)
    {
        // With no school in the token, a person with a temporary password can reach nothing of any school.
        var mustChange = await db.Users.AnyAsync(row => row.Id == userId && row.TemporaryPasswordUntil != null, stop);
        if (mustChange)
            schoolId = null;

        var refreshToken = Secrets.NewRefreshToken();
        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = userId, SchoolId = schoolId, SessionId = sessionId,
            TokenHash = secrets.Hash(refreshToken), ExpiresAt = clock.Now + RefreshLifetime
        });
        await db.SaveChangesAsync(stop);

        var claims = new Dictionary<string, object>
        {
            [CurrentUser.ClaimType] = userId.ToString(), [SessionClaim] = sessionId.ToString()
        };
        if (schoolId is { } school)
            claims[CurrentSchool.ClaimType] = school.ToString();

        var expires = clock.Now + AccessLifetime;
        var accessToken = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = jwt.Issuer, Audience = jwt.Audience, Claims = claims,
            IssuedAt = clock.Now.UtcDateTime, NotBefore = clock.Now.UtcDateTime, Expires = expires.UtcDateTime,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(jwt.Key), SecurityAlgorithms.HmacSha256)
        });
        return new SessionResponse(accessToken, expires, refreshToken, schoolId, schools, mustChange);
    }
}
