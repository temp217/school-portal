namespace SchoolPortal.Api;

/// <summary>Every endpoint in the API, by module.</summary>
public static class Endpoints
{
    public static void MapEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/health", async (AppDbContext db, CancellationToken stop) =>
            await db.Database.CanConnectAsync(stop)
                ? Results.Ok(new { api = "running", database = "connected" })
                : Results.Json(new { api = "running", database = "not reachable" }, statusCode: 503))
            .AllowAnonymous().WithTags("Health");

        // Identity
        app.MapSessions();
        app.MapInvites();
        app.MapStaff();

        // Schools
        app.MapSchool();
        app.MapTerms();
        app.MapSubjects();
        app.MapClasses();

        // Students
        app.MapStudents();
        app.MapParents();
        app.MapPhotos();

        // Attendance
        app.MapGate();
        app.MapRegister();

        // Results
        app.MapUploadScores();
        app.MapTests();
        app.MapTermResults();

        // Notifications
        app.MapNotices();
        app.MapAlerts();
        app.MapDevices();
    }
}
