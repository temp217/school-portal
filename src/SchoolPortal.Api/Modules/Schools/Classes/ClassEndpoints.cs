namespace SchoolPortal.Api.Modules.Schools;

public static class ClassEndpoints
{
    public static void MapClasses(this IEndpointRouteBuilder app)
    {
        var classes = app.MapGroup("/classes").WithTags("Classes");
        classes.MapGet("/", List).RequireAuthorization(Policies.Staff)
            .WithSummary("All classes and their teachers. Teachers see only their own");
        classes.MapPost("/", Create).RequireAuthorization(Policies.Manager).WithSummary("Add a class");
        classes.MapPut("/{classId:guid}", Update).RequireAuthorization(Policies.Manager).WithSummary("Rename a class");
        classes.MapPost("/{classId:guid}/teachers", AssignTeacher).RequireAuthorization(Policies.Manager)
            .WithSummary("Give a class its class teacher or a subject teacher");
        classes.MapDelete("/{classId:guid}/teachers/{assignmentId:guid}", RemoveTeacher)
            .RequireAuthorization(Policies.Manager).WithSummary("Take a teacher off a class");
        classes.MapPost("/{classId:guid}/enrolments", Enrol).RequireAuthorization(Policies.Manager)
            .WithSummary("Put pupils in this class for the current term, or move them to it");
    }

    private static async Task<Ok<List<ClassResponse>>> List(
        AppDbContext db, SchoolAccess access, ICurrentUser currentUser, CancellationToken stop)
    {
        var seesAll = await access.HasRole(SchoolAccess.Office);
        return TypedResults.Ok(await db.Classes
            .Where(row => seesAll || row.Teachers.Any(teacher => teacher.TeacherId == currentUser.Id))
            .OrderBy(row => row.Name).ThenBy(row => row.Arm)
            .Select(row => new ClassResponse(row.Id, row.Name, row.Arm, row.Teachers
                .OrderBy(teacher => teacher.SubjectId != null).ThenBy(teacher => teacher.Teacher.FullName)
                .Select(teacher => new ClassTeacherResponse(teacher.Id, teacher.TeacherId, teacher.Teacher.FullName,
                    teacher.SubjectId, teacher.Subject == null ? null : teacher.Subject.Name)).ToList()))
            .ToListAsync(stop));
    }

    private static async Task<Ok<ClassResponse>> Create(
        SaveClassRequest request, AppDbContext db, CancellationToken stop)
    {
        var row = new SchoolClass { Name = request.Name.Trim(), Arm = request.Arm?.Trim() ?? "" };
        db.Classes.Add(row);
        await db.SaveChangesAsync(stop);
        return TypedResults.Ok(new ClassResponse(row.Id, row.Name, row.Arm, []));
    }

    private static async Task<Results<NoContent, NotFound>> Update(
        Guid classId, SaveClassRequest request, AppDbContext db, CancellationToken stop)
    {
        if (await db.Classes.SingleOrDefaultAsync(row => row.Id == classId, stop) is not { } schoolClass)
            return TypedResults.NotFound();

        schoolClass.Name = request.Name.Trim();
        schoolClass.Arm = request.Arm?.Trim() ?? "";
        await db.SaveChangesAsync(stop);
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, NotFound, ProblemHttpResult>> AssignTeacher(
        Guid classId, AssignTeacherRequest request, AppDbContext db, CancellationToken stop)
    {
        if (!await db.Classes.AnyAsync(row => row.Id == classId, stop))
            return TypedResults.NotFound();
        if (!await db.SchoolMembers.AnyAsync(row => row.UserId == request.TeacherId
            && row.Role == SchoolRole.Teacher && row.Status == MemberStatus.Active, stop))
            return Problems.BadRequest("This person is not an active teacher in this school.");

        db.ClassTeachers.Add(new ClassTeacher
        {
            ClassId = classId, TeacherId = request.TeacherId, SubjectId = request.SubjectId
        });
        await db.SaveChangesAsync(stop);
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, NotFound>> RemoveTeacher(
        Guid classId, Guid assignmentId, AppDbContext db, CancellationToken stop) =>
        await db.ClassTeachers.Where(row => row.Id == assignmentId && row.ClassId == classId)
            .ExecuteDeleteAsync(stop) == 0 ? TypedResults.NotFound() : TypedResults.NoContent();

    private static async Task<Results<NoContent, NotFound, ProblemHttpResult>> Enrol(
        Guid classId, EnrolRequest request, AppDbContext db, CancellationToken stop)
    {
        if (!await db.Classes.AnyAsync(row => row.Id == classId, stop))
            return TypedResults.NotFound();
        if (await db.CurrentTermId(stop) is not { } termId)
            return Problems.Conflict(Problems.NoCurrentTerm);

        var ids = request.StudentIds.Distinct().ToList();
        if (await db.Students.CountAsync(row => ids.Contains(row.Id) && row.Status == StudentStatus.Active, stop)
            != ids.Count)
            return Problems.BadRequest("One or more of these pupils is not in this school, or has left.");

        var existing = await db.Enrolments
            .Where(row => row.TermId == termId && ids.Contains(row.StudentId)).ToListAsync(stop);
        foreach (var enrolment in existing)
            enrolment.ClassId = classId;
        db.Enrolments.AddRange(ids.Except(existing.Select(row => row.StudentId))
            .Select(id => new Enrolment { StudentId = id, ClassId = classId, TermId = termId }));
        await db.SaveChangesAsync(stop);
        return TypedResults.NoContent();
    }
}
