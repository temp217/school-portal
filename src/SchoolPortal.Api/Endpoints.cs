using SchoolPortal.Api.Shared.Responses;

namespace SchoolPortal.Api;

/// <summary>Every endpoint in the API, by module.</summary>
public static class Endpoints
{
    public static void MapEndpoints(this IEndpointRouteBuilder routes)
    {
        // Every answer has the same shape: status, message and data.
        var app = routes.MapGroup("").WithResponseFormat();

        app.MapGet("/health", async (AppDbContext db, CancellationToken stop) =>
            await db.Database.CanConnectAsync(stop)
                ? Results.Ok(new { api = "running", database = "connected" })
                : Results.Json(new { api = "running", database = "not reachable" }, statusCode: 503))
            .AllowAnonymous().WithTags("Health");

        // Identity
        app.MapSessions();
        app.MapInvites();
        app.MapStaff();
        app.MapResetPassword();

        // Schools
        app.MapSchool();
        app.MapBranding();
        app.MapTerms();
        app.MapSubjects();
        app.MapClasses();
        app.MapMoveUp();

        // Students
        app.MapStudents();
        app.MapUploadStudents();
        app.MapParents();
        app.MapPhotos();

        // Attendance
        app.MapGate();
        app.MapRegister();

        // Results
        app.MapUploadScores();
        app.MapTests();
        app.MapTermResults();
        app.MapGrading();
        app.MapReportCards();

        // Notifications
        app.MapNotices();
        app.MapAlerts();
        app.MapDevices();
    }
}
