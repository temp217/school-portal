namespace SchoolPortal.Api.Modules.Notifications;

public static class AlertEndpoints
{
    private const int PageSize = 50;

    public static void MapAlerts(this IEndpointRouteBuilder app) =>
        app.MapGet("/alerts", Mine).RequireAuthorization(Policies.Parent).WithTags("Alerts")
            .WithSummary("Your alerts, newest first, whether or not the push arrived. 50 per page");

    private static async Task<Ok<List<AlertResponse>>> Mine(
        AppDbContext db, ICurrentUser currentUser, CancellationToken stop, [Range(1, 10000)] int page = 1) =>
        TypedResults.Ok(await db.Alerts
            // After a parent is unlinked from a child, the old alerts about that child disappear too.
            .Where(row => row.ParentId == currentUser.Id && (row.StudentId == null
                || db.StudentParents.Any(link => link.StudentId == row.StudentId && link.ParentId == currentUser.Id)))
            .OrderByDescending(row => row.CreatedAt).ThenByDescending(row => row.Id)
            .Skip((page - 1) * PageSize).Take(PageSize)
            .Select(row => new AlertResponse(row.Id, row.Type, row.Title, row.Body, row.StudentId, row.CreatedAt))
            .ToListAsync(stop));
}
