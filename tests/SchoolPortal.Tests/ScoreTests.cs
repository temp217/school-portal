using ClosedXML.Excel;

namespace SchoolPortal.Tests;

public class ScoreTests(ApiFixture api)
{
    private static CancellationToken Stop => TestContext.Current.CancellationToken;

    private static byte[] Excel(params (string Sheet, object?[][] Rows)[] sheets)
    {
        using var book = new XLWorkbook();
        foreach (var (name, rows) in sheets)
        {
            var sheet = book.AddWorksheet(name);
            foreach (var (row, values) in rows.Prepend(["Name", "Score", "Comment"]).Index())
                foreach (var (column, value) in values.Index())
                    sheet.Cell(row + 1, column + 1).Value = XLCellValue.FromObject(value);
        }
        using var file = new MemoryStream();
        book.SaveAs(file);
        return file.ToArray();
    }

    private static MultipartFormDataContent Form(byte[] file, string? confirmCode = null, string title = "Test 1")
    {
        var form = new MultipartFormDataContent
        {
            { new ByteArrayContent(file), "file", "scores.xlsx" },
            { new StringContent(title), "title" }, { new StringContent("20"), "maxScore" }
        };
        if (confirmCode is not null)
            form.Add(new StringContent(confirmCode), "confirmCode");
        return form;
    }

    private async Task AddPupils(TestSchool school, params string[] firstNames)
    {
        var teacher = api.LoginAs(school.TeacherId, school.Id);
        foreach (var (index, name) in firstNames.Index())
            await teacher.Post($"/classes/{school.ClassId}/students",
                new { admissionNo = $"N{index}", firstName = name, lastName = "Eze" }).Is(HttpStatusCode.OK);
    }

    [Fact]
    public async Task The_preview_shows_every_kind_of_problem_and_saves_nothing()
    {
        var school = await TestSchool.Create(api, Stop);
        await AddPupils(school, "Bola", "Chidi", "Dayo", "Efe", "Femi", "Gozie");
        var file = Excel(
            ("maths", [["ada  a", 15, "Good"], ["Bola Eze", null], ["Chidi Eze", 21], ["Dayo Eze", 5], ["Dayo Eze", 6],
                ["Nobody", 5], ["Efe Eze", "ten"], ["Femi Eze", -1]]),
            ("Alchemy", [["Ada A", 1]]));

        var preview = await api.LoginAs(school.TeacherId, school.Id)
            .Post($"/classes/{school.ClassId}/score-uploads/preview", Form(file)).Read<ScorePreviewResponse>();

        RowProblem?[] expected = [null, RowProblem.MissingScore, RowProblem.AboveMaximum, RowProblem.RepeatedName,
            RowProblem.RepeatedName, RowProblem.UnknownName, RowProblem.NotANumber, RowProblem.BelowZero];
        Assert.Equal(expected, preview.Sheets[0].Rows.Select(row => row.Problem));
        Assert.Equal(SheetProblem.UnknownSubject, preview.Sheets[1].Problem);
        Assert.Equal((1, 7), (preview.RowsToSave, preview.RowsToSkip));
        Assert.Equal("Gozie Eze", Assert.Single(preview.MissingPupils).StudentName);
        await using var db = api.OpenDatabase(school.Id);
        Assert.False(await db.Tests.AnyAsync(Stop));
    }

    [Fact]
    public async Task Confirming_saves_once_and_sends_one_alert_for_all_subjects()
    {
        var school = await TestSchool.Create(api, Stop);
        var teacher = api.LoginAs(school.TeacherId, school.Id);
        var parent = api.LoginAs(school.ParentId, school.Id);
        var url = $"/classes/{school.ClassId}/score-uploads";
        var file = Excel(("Maths", [["Ada A", 15.5, "Good"]]), ("English", [["Ada A", 12]]));
        var code = (await teacher.Post($"{url}/preview", Form(file)).Read<ScorePreviewResponse>()).ConfirmCode;

        await teacher.Post(url, Form(Excel(("Maths", [["Ada A", 20]])), code)).Is(HttpStatusCode.Conflict, "previewed");
        await teacher.Post(url, Form(file, code, "Test 2")).Is(HttpStatusCode.Conflict, "previewed");
        var answers = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => teacher.Post(url, Form(file, code))));

        Assert.Single(answers, answer => answer.StatusCode == HttpStatusCode.OK);
        Assert.Equal(2, answers.Count(answer => answer.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal("Ada: Maths 15.5/20, English 12/20",
            Assert.Single(await parent.Get<List<AlertResponse>>("/alerts")).Body);
        Assert.Equal(2, (await parent.Get<List<ChildScoreResponse>>($"/students/{school.PupilId}/scores")).Count);
        await using var db = api.OpenDatabase(school.Id);
        Assert.Equal("ScoresUploaded", (await db.AuditLogs.SingleAsync(Stop)).Action);
    }

    [Fact]
    public async Task The_template_can_be_filled_in_and_uploaded_even_with_two_equal_names()
    {
        var school = await TestSchool.Create(api, Stop);
        await AddPupils(school, "Bola", "Bola");
        var teacher = api.LoginAs(school.TeacherId, school.Id);
        using var book = new XLWorkbook(new MemoryStream(
            await teacher.GetByteArrayAsync($"/classes/{school.ClassId}/score-template", Stop)));
        Assert.Equal(["English", "Maths"], book.Worksheets.Select(sheet => sheet.Name));
        for (var row = 2; row <= 4; row++)
            book.Worksheet("Maths").Cell(row, 2).Value = 10;
        book.Worksheet("English").Delete();
        using var file = new MemoryStream();
        book.SaveAs(file);

        var preview = await teacher.Post($"/classes/{school.ClassId}/score-uploads/preview", Form(file.ToArray()))
            .Read<ScorePreviewResponse>();

        Assert.Equal((3, 0), (preview.RowsToSave, preview.RowsToSkip));
    }

    [Fact]
    public async Task A_subject_teacher_handles_only_their_subject()
    {
        var school = await TestSchool.Create(api, Stop);
        var maths = api.LoginAs(school.SubjectTeacherId, school.Id);
        var file = Excel(("Maths", [["Ada A", 15]]), ("English", [["Ada A", 12]]));

        var preview = await maths.Post($"/classes/{school.ClassId}/score-uploads/preview", Form(file)).Read<ScorePreviewResponse>();

        Assert.Equal([null, SheetProblem.NotYourSubject], preview.Sheets.Select(sheet => sheet.Problem));
        object Typed(Guid subjectId) => new
        {
            subjectId, title = "Quiz", maxScore = 10, scores = new[] { new { studentId = school.PupilId, score = 7 } }
        };
        await maths.Post($"/classes/{school.ClassId}/tests", Typed(school.EnglishId)).Is(HttpStatusCode.Forbidden);
        await maths.Post($"/classes/{school.ClassId}/tests", Typed(school.MathsId)).Is(HttpStatusCode.NoContent);
        await api.LoginAs(school.TeacherId, school.Id).Post($"/classes/{school.ClassId}/tests", Typed(school.EnglishId))
            .Is(HttpStatusCode.NoContent);
        var test = Assert.Single(await maths.Get<List<TestResponse>>($"/classes/{school.ClassId}/tests"));
        Assert.Equal("Maths", test.Subject);
        await maths.Put($"/classes/{school.ClassId}/tests/{test.Id}/scores/{school.PupilId}", new { score = 11 })
            .Is(HttpStatusCode.BadRequest);
        await maths.Put($"/classes/{school.ClassId}/tests/{test.Id}/scores/{school.PupilId}", new { score = 8 })
            .Is(HttpStatusCode.NoContent);
        await using var db = api.OpenDatabase(school.Id);
        Assert.Equal("7 -> 8", (await db.AuditLogs.SingleAsync(row => row.Action == "ScoreChanged", Stop)).Details);
    }

    [Fact]
    public async Task A_file_that_is_not_Excel_is_refused()
    {
        var school = await TestSchool.Create(api, Stop);

        await api.LoginAs(school.TeacherId, school.Id)
            .Post($"/classes/{school.ClassId}/score-uploads/preview", Form("not excel"u8.ToArray()))
            .Is(HttpStatusCode.BadRequest, ".xlsx");
    }
}
