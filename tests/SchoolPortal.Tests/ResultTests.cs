namespace SchoolPortal.Tests;

public class ResultTests(ApiFixture api)
{
    private static CancellationToken Stop => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Results_go_from_draft_to_approved_to_released()
    {
        var school = await TestSchool.Create(api, Stop);
        var teacher = api.LoginAs(school.TeacherId, school.Id);
        var head = api.LoginAs(school.HeadId, school.Id);
        var parent = api.LoginAs(school.ParentId, school.Id);
        var url = $"/classes/{school.ClassId}/results";
        var mine = $"/students/{school.PupilId}/results";
        object Exam(Guid subjectId, decimal score) => new
        {
            subjectId, scores = new[] { new { studentId = school.PupilId, score } }
        };
        await head.Post($"{url}/approve").Is(HttpStatusCode.Conflict, "no results");
        foreach (var (title, score) in new[] { ("Test 1", 15), ("Test 2", 18) })
            await teacher.Post($"/classes/{school.ClassId}/tests", new
            {
                subjectId = school.MathsId, title, maxScore = 20,
                scores = new[] { new { studentId = school.PupilId, score } }
            }).Is(HttpStatusCode.OK);

        // 33 out of 40 is 33 of the 40 test marks. The exam is still missing.
        var calculated = await teacher.Post($"{url}/calculate").Read<CalculatedResponse>();
        Assert.Equal("Maths", Assert.Single(calculated.Missing).Subject);
        await head.Post($"{url}/approve").Is(HttpStatusCode.Conflict, "1 exam scores are missing");
        await teacher.Put($"{url}/exam-scores", Exam(school.MathsId, 61)).Is(HttpStatusCode.BadRequest);
        await teacher.Put($"{url}/exam-scores", Exam(school.MathsId, 40)).Is(HttpStatusCode.OK);
        await teacher.Put($"{url}/exam-scores", Exam(school.EnglishId, 42)).Is(HttpStatusCode.OK);
        await teacher.Put($"{url}/{school.PupilId}/teacher-comment", new { comment = "Well done" }).Is(HttpStatusCode.OK);
        await teacher.Put($"{url}/{school.PupilId}/head-comment", new { comment = "x" }).Is(HttpStatusCode.Forbidden);

        var draft = Assert.Single(await teacher.Get<List<TermResultResponse>>(url));
        Assert.Equal([("English", 42m, "E"), ("Maths", 73m, "A")], draft.Lines.Select(line => (line.Subject, line.Total!.Value, line.Grade)));
        Assert.Equal((57.5m, ResultState.Draft), (draft.Average, draft.State));
        Assert.Empty(await parent.Get<List<TermResultResponse>>(mine));

        await teacher.Post($"{url}/approve").Is(HttpStatusCode.Forbidden);
        await api.LoginAs(school.ProprietorId, school.Id).Post($"{url}/release").Is(HttpStatusCode.Forbidden);
        foreach (var person in new[] { school.SubjectTeacherId, school.OtherTeacherId, school.ParentId })
            await api.LoginAs(person, school.Id).Post($"{url}/release").Is(HttpStatusCode.Forbidden);
        await teacher.Post($"{url}/release").Is(HttpStatusCode.Conflict, "no approved results");
        await head.Post($"{url}/approve").Is(HttpStatusCode.OK);
        await teacher.Put($"{url}/exam-scores", Exam(school.MathsId, 60)).Is(HttpStatusCode.Conflict, "approved");
        Assert.Empty(await parent.Get<List<TermResultResponse>>(mine));

        // The class teacher opens what the head approved. The head may do it too, but not a second time.
        await teacher.Post($"{url}/release").Is(HttpStatusCode.OK);
        await head.Post($"{url}/release").Is(HttpStatusCode.Conflict);
        var released = Assert.Single(await parent.Get<List<TermResultResponse>>(mine));
        Assert.Equal((57.5m, "Well done", "2026/2027 First"), (released.Average, released.TeacherComment, released.Term));
        Assert.Equal("Primary 5 A", released.ClassName);
        Assert.Single(await parent.Get<List<AlertResponse>>("/alerts"), row => row.Type == AlertType.Result);

        await head.Post($"{url}/reopen").Is(HttpStatusCode.OK);
        Assert.Empty(await parent.Get<List<TermResultResponse>>(mine));
        await teacher.Put($"{url}/exam-scores", Exam(school.MathsId, 60)).Is(HttpStatusCode.OK);
        await using var db = api.OpenDatabase(school.Id);
        Assert.True(await db.AuditLogs.AnyAsync(row => row.Details == "40 -> 60", Stop));
    }

    [Theory]
    [InlineData(70, "A"), InlineData(69.99, "B"), InlineData(50, "C"), InlineData(45, "D"), InlineData(40, "E"), InlineData(39.99, "F")]
    public void Grades(decimal total, string grade) => Assert.Equal(grade, GradeScale.Default.For(total));
}
