namespace SchoolPortal.Api.Modules.Identity;

public static class StaffEndpoints
{
    private const int PageSize = 50;

    public static void MapStaff(this IEndpointRouteBuilder app)
    {
        var staff = app.MapGroup("/staff").WithTags("Staff");
        staff.MapGet("/", List).RequireAuthorization(Policies.Manager).WithSummary("Everyone who works in the school");
        staff.MapDelete("/{memberId:guid}", Remove).RequireAuthorization(Policies.Proprietor)
            .WithSummary("Remove a staff member. They lose access at once");
        app.MapGet("/audit-logs", AuditLogs).RequireAuthorization(Policies.Manager).WithTags("Staff")
            .WithSummary("Who changed scores, results and parent links. 50 per page");
    }

    private static async Task<Ok<List<StaffResponse>>> List(AppDbContext db, CancellationToken stop) =>
        TypedResults.Ok(await db.SchoolMembers
            .Where(row => row.Role != SchoolRole.Parent && row.Status == MemberStatus.Active)
            .OrderBy(row => row.User.FullName)
            .Select(row => new StaffResponse(row.Id, row.UserId, row.User.FullName, row.User.Phone, row.Role))
            .ToListAsync(stop));

    private static async Task<Results<NoContent, NotFound>> Remove(
        Guid memberId, AppDbContext db, CancellationToken stop)
    {
        // The proprietor owns the school, so that row cannot be removed here.
        var member = await db.SchoolMembers.SingleOrDefaultAsync(row => row.Id == memberId
            && row.Role != SchoolRole.Parent && row.Role != SchoolRole.Proprietor
            && row.Status == MemberStatus.Active, stop);
        if (member is null)
            return TypedResults.NotFound();

        member.Status = MemberStatus.Removed;
        // Otherwise a teacher who comes back would silently get their old classes again.
        if (member.Role == SchoolRole.Teacher)
            db.ClassTeachers.RemoveRange(await db.ClassTeachers
                .Where(row => row.TeacherId == member.UserId && row.Term.IsCurrent).ToListAsync(stop));
        await db.SaveChangesAsync(stop);
        return TypedResults.NoContent();
    }

    private static async Task<Ok<List<AuditLogResponse>>> AuditLogs(
        AppDbContext db, CancellationToken stop, [Range(1, 10000)] int page = 1) =>
        TypedResults.Ok(await db.AuditLogs.OrderByDescending(row => row.CreatedAt).ThenByDescending(row => row.Id)
            .Skip((page - 1) * PageSize).Take(PageSize)
            .Select(row => new AuditLogResponse(row.Id, row.CreatedAt,
                row.User == null ? null : row.User.FullName, row.Action, row.Record, row.Details))
            .ToListAsync(stop));
}
