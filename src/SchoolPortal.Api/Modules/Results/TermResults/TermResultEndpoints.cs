using System.Linq.Expressions;

namespace SchoolPortal.Api.Modules.Results;

public static class TermResultEndpoints
{
    public static void MapTermResults(this IEndpointRouteBuilder app)
    {
        var tagged = app.MapGroup("").WithTags("Term results");
        var results = tagged.MapGroup("/classes/{classId:guid}/results");
        results.MapPut("/exam-scores", SaveExamScores).RequireAuthorization(Policies.ClassMarker)
            .WithSummary("Enter the exam scores for one subject, out of 60");
        results.MapPost("/calculate", Calculate).RequireAuthorization(Policies.ClassTeacher)
            .WithSummary("Work out totals, averages and grades. Safe to run again");
        results.MapPut("/{studentId:guid}/teacher-comment", TeacherComment)
            .RequireAuthorization(Policies.ClassTeacher).WithSummary("The class teacher's comment");
        results.MapPut("/{studentId:guid}/head-comment", HeadComment)
            .RequireAuthorization(Policies.Head).WithSummary("The head's comment");
        results.MapPost("/approve", Approve).RequireAuthorization(Policies.Head)
            .WithSummary("Lock the results. Parents still cannot see them");
        results.MapPost("/release", Release).RequireAuthorization(Policies.Head)
            .WithSummary("Show the approved results to parents, and alert them");
        results.MapPost("/reopen", Reopen).RequireAuthorization(Policies.Head)
            .WithSummary("Unlock the results to correct them. Hides them from parents again");
        results.MapGet("/", ForClass).RequireAuthorization(Policies.ClassViewer)
            .WithSummary("The results of a class this term");
        tagged.MapGet("/students/{studentId:guid}/results", ForChild).RequireAuthorization(Policies.ChildViewer)
            .WithSummary("One child's results for every term. Parents see only released ones");
    }

    private static async Task<Results<NoContent, ForbidHttpResult, ProblemHttpResult>> SaveExamScores(
        Guid classId, SaveExamScoresRequest request, AppDbContext db, SchoolAccess access,
        ClassResultsService service, ICurrentUser currentUser, CancellationToken stop)
    {
        if ((await access.SubjectsToMark(classId, stop)).All(row => row.Id != request.SubjectId))
            return TypedResults.Forbid();
        if (request.Scores.DistinctBy(entry => entry.StudentId).Count() != request.Scores.Count)
            return Problems.BadRequest("A pupil is in the list twice.");
        if (await db.CurrentTermId(stop) is not { } termId)
            return Problems.Conflict(Problems.NoCurrentTerm);

        await using var transaction = await db.Database.BeginTransactionAsync(stop);
        await service.Lock(classId, stop);
        var results = (await service.LoadAll(classId, termId, stop)).ToDictionary(row => row.StudentId);
        if (request.Scores.Any(entry => !results.ContainsKey(entry.StudentId)))
            return Problems.BadRequest("One or more of these pupils is not in this class.");
        if (results.Values.Any(row => row.ApprovedAt is not null))
            return Problems.Conflict(ClassResultsService.Locked);

        foreach (var entry in request.Scores)
        {
            var result = results[entry.StudentId];
            var line = result.Lines.Find(row => row.SubjectId == request.SubjectId);
            if (line is null)
                service.AddLine(result, line = new ResultLine { SubjectId = request.SubjectId, Grade = "" });
            if (line.ExamScore == entry.Score)
                continue;
            db.Audit(currentUser.Id, "ExamScoreChanged", $"ResultLines/{line.Id}",
                $"{(line.ExamScore is { } old ? $"{old:0.##}" : "none")} -> {entry.Score:0.##}");
            line.ExamScore = entry.Score;
        }
        // Totals and grades must never be older than the scores they come from.
        await service.Calculate(classId, termId, [.. results.Values], stop);
        await db.SaveChangesAsync(stop);
        await transaction.CommitAsync(stop);
        return TypedResults.NoContent();
    }

    private static async Task<Results<Ok<CalculatedResponse>, ProblemHttpResult>> Calculate(
        Guid classId, AppDbContext db, ClassResultsService service, ICurrentUser currentUser, CancellationToken stop)
    {
        if (await db.CurrentTermId(stop) is not { } termId)
            return Problems.Conflict(Problems.NoCurrentTerm);

        await using var transaction = await db.Database.BeginTransactionAsync(stop);
        await service.Lock(classId, stop);
        var results = await service.LoadAll(classId, termId, stop);
        if (results.Any(row => row.ApprovedAt is not null))
            return Problems.Conflict(ClassResultsService.Locked);
        await service.Calculate(classId, termId, results, stop);
        db.Audit(currentUser.Id, "ResultsCalculated", $"Classes/{classId}", $"Term {termId}, {results.Count} pupils");
        await db.SaveChangesAsync(stop);
        await transaction.CommitAsync(stop);

        return TypedResults.Ok(new CalculatedResponse(results.Count, await MissingExams(db, classId, termId, stop)));
    }

    private static Task<Results<NoContent, NotFound, ProblemHttpResult>> TeacherComment(
        Guid classId, Guid studentId, ResultCommentRequest request, AppDbContext db, ClassResultsService service,
        ICurrentUser currentUser, CancellationToken stop) =>
        SaveComment(classId, studentId, "TeacherCommentChanged", result => result.TeacherComment = request.Comment,
            db, service, currentUser, stop);

    private static Task<Results<NoContent, NotFound, ProblemHttpResult>> HeadComment(
        Guid classId, Guid studentId, ResultCommentRequest request, AppDbContext db, ClassResultsService service,
        ICurrentUser currentUser, CancellationToken stop) =>
        SaveComment(classId, studentId, "HeadCommentChanged", result => result.HeadComment = request.Comment,
            db, service, currentUser, stop);

    private static async Task<Results<NoContent, NotFound, ProblemHttpResult>> SaveComment(
        Guid classId, Guid studentId, string action, Action<TermResult> change, AppDbContext db,
        ClassResultsService service, ICurrentUser currentUser, CancellationToken stop)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(stop);
        await service.Lock(classId, stop);
        var termId = await db.CurrentTermId(stop) ?? Guid.Empty;
        var result = await db.TermResults.SingleOrDefaultAsync(row => row.StudentId == studentId
            && row.TermId == termId && db.PupilsIn(classId, termId).Any(pupil => pupil.Id == studentId), stop);
        if (result is null)
            return TypedResults.NotFound();
        if (result.ApprovedAt is not null)
            return Problems.Conflict(ClassResultsService.Locked);

        change(result);
        db.Audit(currentUser.Id, action, $"TermResults/{result.Id}");
        await db.SaveChangesAsync(stop);
        await transaction.CommitAsync(stop);
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> Approve(
        Guid classId, AppDbContext db, ClassResultsService service, ICurrentUser currentUser, SchoolClock clock,
        CancellationToken stop)
    {
        if (await db.CurrentTermId(stop) is not { } termId)
            return Problems.Conflict(Problems.NoCurrentTerm);

        await using var transaction = await db.Database.BeginTransactionAsync(stop);
        await service.Lock(classId, stop);
        var results = await service.LoadAll(classId, termId, stop);
        if (results.Any(row => row.ApprovedAt is not null))
            return Problems.Conflict("These results are already approved.");
        // A test score may have changed since the teacher last calculated.
        await service.Calculate(classId, termId, results, stop);
        if (results.Count == 0 || results.Any(row => row.Lines.Count == 0))
            return Problems.Conflict("There are no results to approve yet.");
        var missing = results.Sum(row => row.Lines.Count(line => line.ExamScore is null));
        if (missing > 0)
            return Problems.Conflict($"{missing} exam scores are missing.");

        foreach (var result in results)
        {
            result.ApprovedAt = clock.Now;
            result.ApprovedById = currentUser.Id;
        }
        db.Audit(currentUser.Id, "ResultsApproved", $"Classes/{classId}", $"Term {termId}, {results.Count} pupils");
        await db.SaveChangesAsync(stop);
        await transaction.CommitAsync(stop);
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> Release(
        Guid classId, AppDbContext db, ClassResultsService service, AlertWriter alerts, ICurrentUser currentUser,
        SchoolClock clock, CancellationToken stop)
    {
        if (await db.CurrentTermId(stop) is not { } termId)
            return Problems.Conflict(Problems.NoCurrentTerm);

        await using var transaction = await db.Database.BeginTransactionAsync(stop);
        await service.Lock(classId, stop);
        var ready = await db.TermResults.Include(row => row.Student)
            .Where(row => row.TermId == termId && row.ApprovedAt != null && row.ReleasedAt == null
                && db.PupilsIn(classId, termId).Any(pupil => pupil.Id == row.StudentId)).ToListAsync(stop);
        if (ready.Count == 0)
            return Problems.Conflict("There are no approved results waiting to be released.");

        foreach (var result in ready)
            result.ReleasedAt = clock.Now;
        var names = ready.ToDictionary(row => row.StudentId, row => row.Student.FirstName);
        await alerts.AddForChildren(names.Keys, AlertType.Result, "Term result is ready",
            id => $"{names[id]}'s term result is ready to view.", stop);
        db.Audit(currentUser.Id, "ResultsReleased", $"Classes/{classId}", $"Term {termId}, {ready.Count} pupils");
        await db.SaveChangesAsync(stop);
        await transaction.CommitAsync(stop);
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> Reopen(
        Guid classId, AppDbContext db, ClassResultsService service, ICurrentUser currentUser, CancellationToken stop)
    {
        if (await db.CurrentTermId(stop) is not { } termId)
            return Problems.Conflict(Problems.NoCurrentTerm);

        await using var transaction = await db.Database.BeginTransactionAsync(stop);
        await service.Lock(classId, stop);
        var results = await db.TermResults.Where(row => row.TermId == termId && row.ApprovedAt != null
            && db.PupilsIn(classId, termId).Any(pupil => pupil.Id == row.StudentId)).ToListAsync(stop);
        if (results.Count == 0)
            return Problems.Conflict("These results are not approved.");

        foreach (var result in results)
            (result.ApprovedAt, result.ApprovedById, result.ReleasedAt) = (null, null, null);
        db.Audit(currentUser.Id, "ResultsReopened", $"Classes/{classId}", $"Term {termId}, {results.Count} pupils");
        await db.SaveChangesAsync(stop);
        await transaction.CommitAsync(stop);
        return TypedResults.NoContent();
    }

    private static async Task<Ok<List<TermResultResponse>>> ForClass(
        Guid classId, AppDbContext db, SchoolAccess access, CancellationToken stop)
    {
        // A subject teacher sees only the lines of their own subjects.
        var seesAll = await access.HasRole(SchoolAccess.Office) || await access.IsClassTeacher(classId);
        var mine = seesAll ? [] : (await access.SubjectsToMark(classId, stop)).ConvertAll(subject => subject.Id);
        var termId = await db.CurrentTermId(stop) ?? Guid.Empty;
        return TypedResults.Ok(await db.TermResults
            .Where(row => row.TermId == termId && db.PupilsIn(classId, termId).Any(pupil => pupil.Id == row.StudentId))
            .OrderBy(row => row.Student.LastName).ThenBy(row => row.Student.FirstName)
            .Select(ToResponse(seesAll, mine)).ToListAsync(stop));
    }

    private static async Task<Ok<List<TermResultResponse>>> ForChild(
        Guid studentId, AppDbContext db, SchoolAccess access, CancellationToken stop)
    {
        // Every teacher of the child passes the policy, but only the class teacher sees a draft.
        var seesDrafts = await access.HasRole(SchoolAccess.Office) || await access.IsClassTeacherOf(studentId);
        return TypedResults.Ok(await db.TermResults
            .Where(row => row.StudentId == studentId && (seesDrafts || row.ReleasedAt != null))
            .OrderByDescending(row => row.Term.StartsOn).Select(ToResponse(true, [])).ToListAsync(stop));
    }

    private static Expression<Func<TermResult, TermResultResponse>> ToResponse(bool allSubjects, List<Guid> subjects) =>
        row => new TermResultResponse(row.StudentId, row.Student.FirstName + " " + row.Student.LastName,
            row.Term.Session + " " + row.Term.Name, row.Average,
            row.ReleasedAt != null ? ResultState.Released
                : row.ApprovedAt != null ? ResultState.Approved : ResultState.Draft,
            row.TeacherComment, row.HeadComment, row.Lines
                .Where(line => allSubjects || subjects.Contains(line.SubjectId)).OrderBy(line => line.Subject.Name)
                .Select(line => new ResultLineResponse(line.Subject.Name, line.TestTotal, line.ExamScore,
                    line.TestTotal + line.ExamScore, line.Grade)).ToList());

    private static Task<List<MissingExamResponse>> MissingExams(
        AppDbContext db, Guid classId, Guid termId, CancellationToken stop) =>
        db.ResultLines.Where(line => line.ExamScore == null && line.TermResult.TermId == termId
                && db.PupilsIn(classId, termId).Any(pupil => pupil.Id == line.TermResult.StudentId))
            .OrderBy(line => line.TermResult.Student.LastName).ThenBy(line => line.Subject.Name)
            .Select(line => new MissingExamResponse(
                line.TermResult.Student.FirstName + " " + line.TermResult.Student.LastName, line.Subject.Name))
            .ToListAsync(stop);
}
