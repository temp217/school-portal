namespace SchoolPortal.Api.Modules.Results;

public static class TestEndpoints
{
    public static void MapTests(this IEndpointRouteBuilder app)
    {
        var tagged = app.MapGroup("").WithTags("Test scores");
        tagged.MapGet("/classes/{classId:guid}/tests", List).RequireAuthorization(Policies.ClassViewer)
            .WithSummary("This term's tests and scores. Subject teachers see their own subjects");
        tagged.MapPost("/classes/{classId:guid}/tests", Add).RequireAuthorization(Policies.ClassMarker)
            .WithSummary("Type in the scores of one test. Parents see them only after /tests/show");
        tagged.MapPost("/classes/{classId:guid}/tests/show", Show).RequireAuthorization(Policies.ClassTeacher)
            .WithSummary("Show the scores of one test, in all its subjects, to parents, and alert them");
        tagged.MapPost("/classes/{classId:guid}/tests/hide", Hide).RequireAuthorization(Policies.ClassTeacher)
            .WithSummary("Hide the scores of one test from parents again");
        tagged.MapPut("/classes/{classId:guid}/tests/{testId:guid}/scores/{studentId:guid}", ChangeScore)
            .RequireAuthorization(Policies.ClassMarker).WithSummary("Correct or add one score");
        tagged.MapGet("/students/{studentId:guid}/scores", ForChild).RequireAuthorization(Policies.ChildViewer)
            .WithSummary("One child's test scores this term. Parents see only the tests that the class teacher has shown");
    }

    private static async Task<Ok<List<TestResponse>>> List(
        Guid classId, AppDbContext db, SchoolAccess access, CancellationToken stop)
    {
        var seesAll = await access.HasRole(SchoolAccess.Office);
        var mine = seesAll ? [] : (await access.SubjectsToMark(classId, stop)).ConvertAll(subject => subject.Id);
        return TypedResults.Ok(await db.Tests
            .Where(test => test.ClassId == classId && test.Term.IsCurrent
                && (seesAll || mine.Contains(test.SubjectId)))
            .OrderByDescending(test => test.CreatedAt).ThenBy(test => test.Subject.Name)
            .Select(test => new TestResponse(test.Id, test.SubjectId, test.Subject.Name, test.Title, test.MaxScore,
                test.CreatedAt, test.Scores.OrderBy(row => row.Student.LastName).ThenBy(row => row.Student.FirstName)
                    .Select(row => new TestScoreResponse(row.StudentId,
                        row.Student.FirstName + " " + row.Student.LastName, row.Score, row.Comment)).ToList(),
                test.ShownAt != null))
            .ToListAsync(stop));
    }

    private static async Task<Results<NoContent, ForbidHttpResult, ProblemHttpResult>> Add(
        Guid classId, AddTestRequest request, AppDbContext db, SchoolAccess access, ICurrentUser currentUser,
        CancellationToken stop)
    {
        var subject = (await access.SubjectsToMark(classId, stop)).Find(row => row.Id == request.SubjectId);
        if (subject is null)
            return TypedResults.Forbid();
        if (await db.CurrentTermId(stop) is not { } termId)
            return Problems.Conflict(Problems.NoCurrentTerm);
        var pupils = await db.PupilsIn(classId, termId).Select(row => row.Id).ToListAsync(stop);
        if (request.Scores.Any(entry => !pupils.Contains(entry.StudentId)))
            return Problems.BadRequest("One or more of these pupils is not in this class.");
        var title = request.Title.Trim();
        if (await db.Tests.AnyAsync(row => row.ClassId == classId && row.TermId == termId
            && row.SubjectId == subject.Id && row.Title == title, stop))
            return Problems.Conflict("This subject already has a test with this title.");

        var test = new SubjectTest
        {
            ClassId = classId, TermId = termId, SubjectId = subject.Id, Title = title, MaxScore = request.MaxScore
        };
        test.Scores.AddRange(request.Scores.Select(entry => new TestScore
        {
            StudentId = entry.StudentId, Score = entry.Score, Comment = entry.Comment
        }));
        db.Tests.Add(test);
        db.Audit(currentUser.Id, "ScoresTyped", $"Tests/{test.Id}", $"{title}, {test.Scores.Count} saved");
        await db.SaveChangesAsync(stop);
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> Show(
        Guid classId, TestTitleRequest request, AppDbContext db, ClassResultsService service, AlertWriter alerts,
        ICurrentUser currentUser, SchoolClock clock, CancellationToken stop)
    {
        if (await db.CurrentTermId(stop) is not { } termId)
            return Problems.Conflict(Problems.NoCurrentTerm);

        // The lock stops a double press from alerting the parents twice.
        await using var transaction = await db.Database.BeginTransactionAsync(stop);
        await service.Lock(classId, stop);
        var title = request.Title.Trim();
        var tests = await db.Tests.Include(row => row.Subject)
            .Where(row => row.ClassId == classId && row.TermId == termId && row.Title == title && row.ShownAt == null)
            .OrderBy(row => row.Subject.Name).ToListAsync(stop);
        if (tests.Count == 0)
            return Problems.Conflict("There is no hidden test with this title.");

        foreach (var test in tests)
            test.ShownAt = clock.Now;
        // One alert for each child, however many subjects the test has.
        var ids = tests.ConvertAll(test => test.Id);
        var names = await db.PupilsIn(classId, termId).ToDictionaryAsync(row => row.Id, row => row.FirstName, stop);
        var scores = (await db.TestScores.AsNoTracking().Where(row => ids.Contains(row.TestId)).ToListAsync(stop))
            .Where(row => names.ContainsKey(row.StudentId)).ToLookup(row => row.StudentId);
        await alerts.AddForChildren([.. scores.Select(group => group.Key)], AlertType.Score, $"Scores: {title}",
            id => $"{names[id]}: " + string.Join(", ",
                from test in tests
                join score in scores[id] on test.Id equals score.TestId
                select $"{test.Subject.Name} {score.Score:0.##}/{test.MaxScore:0.##}"), stop);
        db.Audit(currentUser.Id, "ScoresShown", $"Classes/{classId}", $"{title}, {tests.Count} subjects");
        await db.SaveChangesAsync(stop);
        await transaction.CommitAsync(stop);
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> Hide(
        Guid classId, TestTitleRequest request, AppDbContext db, ICurrentUser currentUser, CancellationToken stop)
    {
        var title = request.Title.Trim();
        var tests = await db.Tests.Where(row => row.ClassId == classId && row.Term.IsCurrent && row.Title == title
            && row.ShownAt != null).ToListAsync(stop);
        if (tests.Count == 0)
            return Problems.Conflict("Parents cannot see a test with this title.");

        foreach (var test in tests)
            test.ShownAt = null;
        db.Audit(currentUser.Id, "ScoresHidden", $"Classes/{classId}", $"{title}, {tests.Count} subjects");
        await db.SaveChangesAsync(stop);
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, NotFound, ProblemHttpResult>> ChangeScore(
        Guid classId, Guid testId, Guid studentId, ChangeScoreRequest request, AppDbContext db,
        SchoolAccess access, ICurrentUser currentUser, CancellationToken stop)
    {
        var test = await db.Tests.SingleOrDefaultAsync(
            row => row.Id == testId && row.ClassId == classId && row.Term.IsCurrent, stop);
        if (test is null || (await access.SubjectsToMark(classId, stop)).All(row => row.Id != test.SubjectId)
            || !await db.PupilsIn(classId, test.TermId).AnyAsync(row => row.Id == studentId, stop))
            return TypedResults.NotFound();
        if (request.Score > test.MaxScore)
            return Problems.BadRequest($"The maximum is {test.MaxScore:0.##}.");
        if (await db.TermResults.AnyAsync(row => row.StudentId == studentId && row.TermId == test.TermId
            && row.ApprovedAt != null, stop))
            return Problems.Conflict(ClassResultsService.Locked);

        var score = await db.TestScores.SingleOrDefaultAsync(
            row => row.TestId == testId && row.StudentId == studentId, stop);
        var before = score is null ? "none" : $"{score.Score:0.##}";
        if (score is null)
            db.TestScores.Add(score = new TestScore { TestId = testId, StudentId = studentId });
        score.Score = request.Score;
        score.Comment = request.Comment;
        db.Audit(currentUser.Id, "ScoreChanged", $"TestScores/{score.Id}", $"{before} -> {request.Score:0.##}");
        await db.SaveChangesAsync(stop);
        return TypedResults.NoContent();
    }

    private static async Task<Ok<List<ChildScoreResponse>>> ForChild(
        Guid studentId, AppDbContext db, SchoolAccess access, CancellationToken stop)
    {
        var isStaff = await access.HasRole(SchoolAccess.Office) || await access.TeachesPupil(studentId);
        return TypedResults.Ok(await db.TestScores.Where(row => row.StudentId == studentId && row.Test.Term.IsCurrent
                && (isStaff || row.Test.ShownAt != null))
            .OrderByDescending(row => row.Test.CreatedAt).ThenBy(row => row.Test.Subject.Name)
            .Select(row => new ChildScoreResponse(row.TestId, row.Test.Subject.Name, row.Test.Title, row.Score,
                row.Test.MaxScore, row.Comment, row.Test.CreatedAt)).ToListAsync(stop));
    }
}
