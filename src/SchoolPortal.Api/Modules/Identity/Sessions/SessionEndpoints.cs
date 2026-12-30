using System.Security.Claims;

namespace SchoolPortal.Api.Modules.Identity;

public static class SessionEndpoints
{
    public static void MapSessions(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/auth").WithTags("Login");

        auth.MapPost("/login", Login).AllowAnonymous().RequireRateLimiting(RateLimits.PerAddress)
            .WithSummary("Log in with a phone number and password");
        auth.MapPost("/refresh", Refresh).AllowAnonymous().RequireRateLimiting(RateLimits.PerAddress)
            .WithSummary("Swap a refresh token for new tokens. Each one works once");
        auth.MapPost("/choose-school", ChooseSchool).RequireAuthorization()
            .WithSummary("Pick a school after login, or change to another one");
        auth.MapPost("/logout", Logout).RequireAuthorization().WithSummary("End this login");
        auth.MapPost("/change-password", ChangePassword).RequireAuthorization()
            .WithSummary("Change your password. Every other login is ended");
        auth.MapGet("/me", Me).RequireAuthorization().WithSummary("Who you are, and your schools and roles");
    }

    private const string TemporaryEnded = "This temporary password has ended. Ask the school for a new one.";

    private static async Task<Results<Ok<SessionResponse>, ProblemHttpResult>> Login(
        LoginRequest request, AppDbContext db, SessionService sessions, PhoneLimiter limiter,
        SchoolClock clock, CancellationToken stop)
    {
        if (limiter.IsBlocked(request.Phone))
            return Problems.TooManyTries();

        var user = await db.Users.SingleOrDefaultAsync(row => row.Phone == request.Phone, stop);
        if (!Passwords.IsCorrect(user, request.Password))
            return Problems.Unauthorized("The phone number or password is wrong.");
        if (user!.TemporaryPasswordUntil <= clock.Now)
            return Problems.Unauthorized(TemporaryEnded);

        user.LastLoginAt = clock.Now;
        return TypedResults.Ok(await sessions.Start(user.Id, null, stop));
    }

    private static async Task<Results<Ok<SessionResponse>, ProblemHttpResult>> Refresh(
        RefreshRequest request, SessionService sessions, CancellationToken stop) =>
        await sessions.Refresh(request.RefreshToken, stop) is { } session
            ? TypedResults.Ok(session)
            : Problems.Unauthorized("Log in again.");

    private static async Task<Results<Ok<SessionResponse>, ForbidHttpResult>> ChooseSchool(
        ChooseSchoolRequest request, ClaimsPrincipal caller, ICurrentUser currentUser,
        SessionService sessions, CancellationToken stop)
    {
        // The id comes from the body, so it only counts after checking that the person belongs there.
        var schools = await sessions.SchoolsOf(currentUser.Id, stop);
        if (schools.All(school => school.SchoolId != request.SchoolId))
            return TypedResults.Forbid();

        if (SessionOf(caller) is { } old)
            await sessions.End(old, stop);
        return TypedResults.Ok(await sessions.Start(currentUser.Id, request.SchoolId, stop));
    }

    private static async Task<NoContent> Logout(
        ClaimsPrincipal caller, SessionService sessions, CancellationToken stop)
    {
        if (SessionOf(caller) is { } session)
            await sessions.End(session, stop);
        return TypedResults.NoContent();
    }

    private static async Task<Results<Ok<SessionResponse>, ProblemHttpResult>> ChangePassword(
        ChangePasswordRequest request, AppDbContext db, ICurrentUser currentUser, ICurrentSchool school,
        SessionService sessions, PhoneLimiter limiter, SchoolClock clock, CancellationToken stop)
    {
        var user = await db.Users.SingleOrDefaultAsync(row => row.Id == currentUser.Id, stop);
        if (user is not null && limiter.IsBlocked(user.Phone))
            return Problems.TooManyTries();
        if (!Passwords.IsCorrect(user, request.CurrentPassword))
            return Problems.BadRequest("The current password is wrong.");

        if (user!.TemporaryPasswordUntil <= clock.Now)
            return Problems.Unauthorized(TemporaryEnded);
        if (request.NewPassword == request.CurrentPassword)
            return Problems.BadRequest("Choose a password that is different from the current one.");

        user.PasswordHash = Passwords.Hash(request.NewPassword);
        user.TemporaryPasswordUntil = null;
        await db.SaveChangesAsync(stop);
        await sessions.EndAll(user.Id, stop);
        return TypedResults.Ok(await sessions.Start(user.Id, school.SchoolId, stop));
    }

    private static async Task<Results<Ok<MeResponse>, NotFound>> Me(
        AppDbContext db, ICurrentUser currentUser, ICurrentSchool school, SessionService sessions,
        CancellationToken stop) =>
        await db.Users.AsNoTracking().SingleOrDefaultAsync(row => row.Id == currentUser.Id, stop) is { } user
            ? TypedResults.Ok(new MeResponse(user.Id, user.FullName, user.Phone, school.SchoolId,
                await sessions.SchoolsOf(user.Id, stop)))
            : TypedResults.NotFound();

    private static Guid? SessionOf(ClaimsPrincipal caller) =>
        Guid.TryParse(caller.FindFirst(SessionService.SessionClaim)?.Value, out var id) ? id : null;
}
