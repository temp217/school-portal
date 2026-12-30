using ClosedXML.Excel;

namespace SchoolPortal.Tests;

public class GradingTests(ApiFixture api)
{
    private const string Url = "/school/grading";
    private static CancellationToken Stop => TestContext.Current.CancellationToken;
    private static readonly object[] Senior =
        [new { grade = "F9", from = 0 }, new { grade = "A1", from = 75 }, new { grade = "B2", from = 70 }, new { grade = "C4", from = 50 }];

    private static object Body(int testPart, params object[] grades) => new { testPart, grades };

    [Fact]
    public async Task The_head_changes_the_split_and_the_grades()
    {
        var school = await TestSchool.Create(api, Stop);
        var head = api.LoginAs(school.HeadId, school.Id);
        var teacher = api.LoginAs(school.TeacherId, school.Id);
        var results = $"/classes/{school.ClassId}/results";
        Task<HttpResponseMessage> Exam(decimal score) => teacher.Put($"{results}/exam-scores", new
        {
            subjectId = school.MathsId, scores = new[] { new { studentId = school.PupilId, score } }
        });
        async Task<TermResultResponse> Result() => Assert.Single(await teacher.Get<List<TermResultResponse>>(results));

        var usual = await teacher.Get<GradingResponse>(Url);
        Assert.Equal((40, 60, 6, true), (usual.TestPart, usual.ExamPart, usual.Grades.Count, usual.CanChangeSplit));
        await teacher.Post($"/classes/{school.ClassId}/tests", new
        {
            subjectId = school.MathsId, title = "Test", maxScore = 20, scores = new[] { new { studentId = school.PupilId, score = 15 } }
        }).Is(HttpStatusCode.OK);
        await teacher.Post($"{results}/calculate").Is(HttpStatusCode.OK);
        Assert.Equal((40, 30m), ((await Result()).TestPart, (await Result()).Lines.Single().TestTotal));

        // Results that are there already follow at once.
        var saved = await head.Put(Url, Body(30, Senior)).Read<GradingResponse>();
        Assert.Equal((30, 70), (saved.TestPart, saved.ExamPart));
        Assert.Equal(["A1", "B2", "C4", "F9"], saved.Grades.Select(row => row.Grade));
        Assert.Equal((30, 22.5m), ((await Result()).TestPart, (await Result()).Lines.Single().TestTotal));

        await Exam(70.5m).Is(HttpStatusCode.BadRequest, "out of 70");
        await Exam(50).Is(HttpStatusCode.OK);
        Assert.Equal((72.5m, "B2"), ((await Result()).Average, (await Result()).Lines.Single().Grade));
        using var book = new XLWorkbook(new MemoryStream(
            await teacher.GetByteArrayAsync($"/classes/{school.ClassId}/exam-template", Stop)));
        Assert.Equal(("Tests (out of 30)", 22.5), (book.Worksheet("Maths").Cell(1, 3).GetString(), book.Worksheet("Maths").Cell(2, 3).GetDouble()));

        // An exam score is out of 70 now, so the split must stay. The grades may still change.
        Assert.False((await head.Get<GradingResponse>(Url)).CanChangeSplit);
        await head.Put(Url, Body(40, Senior)).Is(HttpStatusCode.Conflict, "out of 70");
        await head.Put(Url, Body(30, new { grade = "Pass", from = 50 }, new { grade = "Fail", from = 0 })).Is(HttpStatusCode.OK);
        Assert.Equal("Pass", (await Result()).Lines.Single().Grade);

        // Approved results do not change any more.
        await head.Post($"{results}/approve").Is(HttpStatusCode.OK);
        await head.Put(Url, Body(30, Senior)).Is(HttpStatusCode.OK);
        Assert.Equal("Pass", (await Result()).Lines.Single().Grade);
        await head.Post($"{results}/reopen").Is(HttpStatusCode.OK);
        await teacher.Post($"{results}/calculate").Is(HttpStatusCode.OK);
        Assert.Equal("B2", (await Result()).Lines.Single().Grade);

        await using var db = api.OpenDatabase(school.Id);
        Assert.True(await db.AuditLogs.AnyAsync(row => row.Action == "GradingChanged" && row.Details!.StartsWith("tests 40, A from 70"), Stop));
    }

    [Fact]
    public async Task An_old_result_keeps_the_split_it_was_worked_out_with()
    {
        var school = await TestSchool.Create(api, Stop);
        var head = api.LoginAs(school.HeadId, school.Id);
        await api.LoginAs(school.TeacherId, school.Id).Put($"/classes/{school.ClassId}/results/exam-scores", new
        {
            subjectId = school.MathsId, scores = new[] { new { studentId = school.PupilId, score = 60 } }
        }).Is(HttpStatusCode.OK);
        var term = await head.Post("/terms", new { session = "2026/2027", name = "Second", startsOn = "2027-01-05", endsOn = "2027-04-01" }).Read<TermResponse>();
        await head.Post($"/terms/{term.Id}/make-current").Is(HttpStatusCode.OK);

        await head.Put(Url, Body(20, Senior)).Is(HttpStatusCode.OK);

        var old = Assert.Single(await head.Get<List<TermResultResponse>>($"/students/{school.PupilId}/results"));
        Assert.Equal((40, 60m, "B"), (old.TestPart, old.Average, old.Lines.Single().Grade));
    }

    [Fact]
    public async Task Only_the_head_changes_them_and_wrong_lists_are_refused()
    {
        var school = await TestSchool.Create(api, Stop);
        foreach (var person in new[] { school.ProprietorId, school.OfficeId, school.TeacherId, school.ParentId })
        {
            await api.LoginAs(person, school.Id).Get<GradingResponse>(Url);
            await api.LoginAs(person, school.Id).Put(Url, Body(30, Senior)).Is(HttpStatusCode.Forbidden);
        }

        var head = api.LoginAs(school.HeadId, school.Id);
        object pass = new { grade = "Pass", from = 50 }, fail = new { grade = "Fail", from = 0 };
        await head.Put(Url, Body(5, pass, fail)).Is(HttpStatusCode.BadRequest);
        await head.Put(Url, Body(40, pass)).Is(HttpStatusCode.BadRequest);
        await head.Put(Url, Body(40, pass, new { grade = "Fail", from = 10 })).Is(HttpStatusCode.BadRequest, "start from 0");
        await head.Put(Url, Body(40, pass, new { grade = "pass ", from = 0 })).Is(HttpStatusCode.BadRequest, "twice");
        await head.Put(Url, Body(40, fail, new { grade = "E", from = 0 })).Is(HttpStatusCode.BadRequest, "same total");

        // Another school keeps the usual ones.
        await head.Put(Url, Body(30, Senior)).Is(HttpStatusCode.OK);
        var other = await TestSchool.Create(api, Stop);
        Assert.Equal(40, (await api.LoginAs(other.HeadId, other.Id).Get<GradingResponse>(Url)).TestPart);
    }
}
