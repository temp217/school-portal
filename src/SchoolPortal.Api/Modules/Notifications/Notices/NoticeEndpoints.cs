namespace SchoolPortal.Api.Modules.Notifications;

public static class NoticeEndpoints
{
    private const int PageSize = 50;

    public static void MapNotices(this IEndpointRouteBuilder app)
    {
        var notices = app.MapGroup("/notices").WithTags("Notices");
        notices.MapPost("/", Send).RequireAuthorization(Policies.Staff)
            .WithSummary("Send a notice. For the head and office. A class teacher can send to their own class only");
        notices.MapGet("/", List).RequireAuthorization(Policies.Member)
            .WithSummary("The notices for you, newest first. 50 per page");
        notices.MapPut("/{noticeId:guid}/reply", Reply).RequireAuthorization(Policies.Parent)
            .WithSummary("Answer yes or no for one child. A second answer changes the first");
        notices.MapGet("/{noticeId:guid}/replies", Replies).RequireAuthorization(Policies.Staff)
            .WithSummary("The answers, for the sender, the class teacher, office, head or proprietor");
    }

    private static async Task<Results<Ok<NoticeResponse>, ForbidHttpResult>> Send(
        SendNoticeRequest request, AppDbContext db, AlertWriter alerts, SchoolAccess access,
        ICurrentUser currentUser, CancellationToken stop)
    {
        if (!await access.HasRole(SchoolAccess.Desk)
            && !(request.ClassId is { } classId && await access.IsClassTeacher(classId)))
            return TypedResults.Forbid();

        var notice = new Notice
        {
            Title = request.Title, Body = request.Body, ClassId = request.ClassId,
            NeedsReply = request.NeedsReply, SentById = currentUser.Id
        };
        db.Notices.Add(notice);
        var parents = await db.StudentParents
            .Where(link => link.Student.Status == StudentStatus.Active && (request.ClassId == null
                || link.Student.Enrolments.Any(row => row.Term.IsCurrent && row.ClassId == request.ClassId)))
            .Select(link => link.ParentId).Distinct().ToListAsync(stop);
        alerts.AddForParents(parents, AlertType.Notice, notice.Title, notice.Body);
        await db.SaveChangesAsync(stop);

        var sender = await db.Users.Where(row => row.Id == currentUser.Id).Select(row => row.FullName).SingleAsync(stop);
        return TypedResults.Ok(new NoticeResponse(notice.Id, notice.Title, notice.Body, notice.ClassId,
            notice.NeedsReply, sender, notice.CreatedAt, []));
    }

    private static async Task<Ok<List<NoticeResponse>>> List(
        AppDbContext db, SchoolAccess access, ICurrentUser currentUser, CancellationToken stop,
        [Range(1, 10000)] int page = 1)
    {
        var me = currentUser.Id;
        var seesAll = await access.HasRole(SchoolAccess.Office);
        return TypedResults.Ok(await db.Notices
            .Where(row => seesAll || row.ClassId == null || row.SentById == me
                || row.Class!.Teachers.Any(teacher => teacher.Term.IsCurrent && teacher.TeacherId == me)
                || row.Class!.Enrolments.Any(place => place.Term.IsCurrent
                    && place.Student.Parents.Any(link => link.ParentId == me)))
            .OrderByDescending(row => row.CreatedAt).ThenByDescending(row => row.Id)
            .Skip((page - 1) * PageSize).Take(PageSize)
            .Select(row => new NoticeResponse(row.Id, row.Title, row.Body, row.ClassId, row.NeedsReply,
                row.SentBy.FullName, row.CreatedAt, row.Replies.Where(reply => reply.ParentId == me)
                    .Select(reply => new MyReplyResponse(reply.StudentId, reply.Answer)).ToList()))
            .ToListAsync(stop));
    }

    private static async Task<Results<NoContent, NotFound, ForbidHttpResult, ProblemHttpResult>> Reply(
        Guid noticeId, ReplyRequest request, AppDbContext db, SchoolAccess access, ICurrentUser currentUser,
        CancellationToken stop)
    {
        if (!await access.IsParentOf(request.StudentId))
            return TypedResults.Forbid();
        var childClass = await access.CurrentClassOf(request.StudentId);
        var notice = await db.Notices.SingleOrDefaultAsync(
            row => row.Id == noticeId && (row.ClassId == null || row.ClassId == childClass), stop);
        if (notice is null)
            return TypedResults.NotFound();
        if (!notice.NeedsReply)
            return Problems.Conflict("This notice does not ask for an answer.");

        var reply = await db.NoticeReplies.SingleOrDefaultAsync(
            row => row.NoticeId == noticeId && row.StudentId == request.StudentId, stop);
        if (reply is null)
            db.NoticeReplies.Add(reply = new NoticeReply { NoticeId = noticeId, StudentId = request.StudentId });
        reply.ParentId = currentUser.Id;
        reply.Answer = request.Answer;
        await db.SaveChangesAsync(stop);
        return TypedResults.NoContent();
    }

    private static async Task<Results<Ok<List<NoticeReplyResponse>>, NotFound, ForbidHttpResult>> Replies(
        Guid noticeId, AppDbContext db, SchoolAccess access, ICurrentUser currentUser, CancellationToken stop)
    {
        if (await db.Notices.SingleOrDefaultAsync(row => row.Id == noticeId, stop) is not { } notice)
            return TypedResults.NotFound();
        if (notice.SentById != currentUser.Id && !await access.HasRole(SchoolAccess.Office)
            && !(notice.ClassId is { } classId && await access.IsClassTeacher(classId)))
            return TypedResults.Forbid();

        return TypedResults.Ok(await db.NoticeReplies.Where(row => row.NoticeId == noticeId)
            .OrderBy(row => row.Student.LastName).ThenBy(row => row.Student.FirstName)
            .Select(row => new NoticeReplyResponse(row.StudentId,
                row.Student.FirstName + " " + row.Student.LastName, row.Parent.FullName, row.Answer))
            .ToListAsync(stop));
    }
}
