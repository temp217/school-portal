namespace SchoolPortal.Api.Modules.Schools;

public static class ClassEndpoints
{
    public static void MapClasses(this IEndpointRouteBuilder app)
    {
        var classes = app.MapGroup("/classes").WithTags("Classes");
        classes.MapGet("/", List).RequireAuthorization(Policies.Staff)
            .WithSummary("All classes and this term's teachers. Teachers see only their own");
        classes.MapPost("/", Create).RequireAuthorization(Policies.Manager).WithSummary("Add a class");
        classes.MapPut("/{classId:guid}", Update).RequireAuthorization(Policies.Manager).WithSummary("Rename a class");
        classes.MapPut("/{classId:guid}/subjects", ChooseSubjects).RequireAuthorization(Policies.Head)
            .WithSummary("Choose the subjects of a class. An empty list means every subject");
        classes.MapPost("/{classId:guid}/teachers", AssignTeacher).RequireAuthorization(Policies.Manager)
            .WithSummary("Give a class its class teacher or a subject teacher for the current term");
        classes.MapDelete("/{classId:guid}/teachers/{assignmentId:guid}", RemoveTeacher)
            .RequireAuthorization(Policies.Manager).WithSummary("Take a teacher off a class");
        classes.MapPost("/{classId:guid}/enrolments", Enrol).RequireAuthorization(Policies.ClassPlacer)
            .WithSummary("Put pupils in this class for the current term. Only the head can move one from another class");
    }

    private static async Task<Ok<List<ClassResponse>>> List(
        AppDbContext db, SchoolAccess access, ICurrentUser currentUser, CancellationToken stop)
    {
        var seesAll = await access.HasRole(SchoolAccess.Office);
        return TypedResults.Ok(await db.Classes
            .Where(row => seesAll
                || row.Teachers.Any(teacher => teacher.Term.IsCurrent && teacher.TeacherId == currentUser.Id))
            .OrderBy(row => row.Name).ThenBy(row => row.Arm)
            .Select(row => new ClassResponse(row.Id, row.Name, row.Arm, row.Teachers
                .Where(teacher => teacher.Term.IsCurrent)
                .OrderBy(teacher => teacher.SubjectId != null).ThenBy(teacher => teacher.Teacher.FullName)
                .Select(teacher => new ClassTeacherResponse(teacher.Id, teacher.TeacherId, teacher.Teacher.FullName,
                    teacher.SubjectId, teacher.Subject == null ? null : teacher.Subject.Name)).ToList(),
                row.Subjects.OrderBy(chosen => chosen.Subject.Name)
                    .Select(chosen => new SubjectResponse(chosen.SubjectId, chosen.Subject.Name)).ToList()))
            .ToListAsync(stop));
    }

    private static async Task<Ok<ClassResponse>> Create(
        SaveClassRequest request, AppDbContext db, CancellationToken stop)
    {
        var row = new SchoolClass { Name = request.Name.Trim(), Arm = request.Arm?.Trim() ?? "" };
        db.Classes.Add(row);
        await db.SaveChangesAsync(stop);
        return TypedResults.Ok(new ClassResponse(row.Id, row.Name, row.Arm, [], []));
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
        if (request.SubjectId is { } subjectId && !await db.SubjectsIn(classId).AnyAsync(row => row.Id == subjectId, stop))
            return Problems.BadRequest("This class does not do this subject.");
        if (await db.CurrentTermId(stop) is not { } termId)
            return Problems.Conflict(Problems.NoCurrentTerm);

        db.ClassTeachers.Add(new ClassTeacher
        {
            ClassId = classId, TermId = termId, TeacherId = request.TeacherId, SubjectId = request.SubjectId
        });
        await db.SaveChangesAsync(stop);
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, NotFound, ProblemHttpResult>> ChooseSubjects(
        Guid classId, ChooseSubjectsRequest request, AppDbContext db, CancellationToken stop)
    {
        if (!await db.Classes.AnyAsync(row => row.Id == classId, stop))
            return TypedResults.NotFound();
        var ids = request.SubjectIds.Distinct().ToList();
        if (await db.Subjects.CountAsync(row => ids.Contains(row.Id), stop) != ids.Count)
            return Problems.BadRequest("One or more of these subjects is not in this school.");

        // Without this, scores would stay in the results that nobody can correct any more.
        var inUse = ids.Count == 0 ? null : await db.Subjects.Where(subject => !ids.Contains(subject.Id)
                && (db.Tests.Any(test => test.ClassId == classId && test.Term.IsCurrent && test.SubjectId == subject.Id)
                    || db.ResultLines.Any(line => line.SubjectId == subject.Id && line.ExamScore != null
                        && line.TermResult.Term.IsCurrent && line.TermResult.Student.Enrolments.Any(
                            place => place.ClassId == classId && place.TermId == line.TermResult.TermId))
                    || db.ClassTeachers.Any(row => row.ClassId == classId && row.Term.IsCurrent
                        && row.SubjectId == subject.Id)))
            .OrderBy(subject => subject.Name).Select(subject => subject.Name).FirstOrDefaultAsync(stop);
        if (inUse is not null)
            return Problems.Conflict($"{inUse} has a teacher or scores in this class this term, so it must stay.");

        var before = await db.ClassSubjects.Where(row => row.ClassId == classId).ToListAsync(stop);
        db.ClassSubjects.RemoveRange(before.Where(row => !ids.Contains(row.SubjectId)));
        db.ClassSubjects.AddRange(ids.Except(before.Select(row => row.SubjectId))
            .Select(id => new ClassSubject { ClassId = classId, SubjectId = id }));
        await db.SaveChangesAsync(stop);
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, NotFound>> RemoveTeacher(
        Guid classId, Guid assignmentId, AppDbContext db, CancellationToken stop) =>
        await db.ClassTeachers.Where(row => row.Id == assignmentId && row.ClassId == classId && row.Term.IsCurrent)
            .ExecuteDeleteAsync(stop) == 0 ? TypedResults.NotFound() : TypedResults.NoContent();

    private static async Task<Results<NoContent, NotFound, ProblemHttpResult>> Enrol(
        Guid classId, EnrolRequest request, AppDbContext db, SchoolAccess access, CancellationToken stop)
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
        // A teacher picks pupils who have no class yet, and cannot take one from another teacher.
        if (existing.Any(row => row.ClassId != classId) && !await access.HasRole(SchoolRole.Head))
            return Problems.Conflict("One or more of these pupils is already in another class. Ask the head to move them.");
        foreach (var enrolment in existing)
            enrolment.ClassId = classId;
        db.Enrolments.AddRange(ids.Except(existing.Select(row => row.StudentId))
            .Select(id => new Enrolment { StudentId = id, ClassId = classId, TermId = termId }));
        await db.SaveChangesAsync(stop);
        return TypedResults.NoContent();
    }
}
