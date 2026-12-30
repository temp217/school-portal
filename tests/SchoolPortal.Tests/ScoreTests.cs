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
    public async Task Confirming_saves_once_and_parents_see_it_when_the_class_teacher_shows_it()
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
        var mine = $"/students/{school.PupilId}/scores";
        Assert.Empty(await parent.Get<List<AlertResponse>>("/alerts"));
        Assert.Empty(await parent.Get<List<ChildScoreResponse>>(mine));
        Assert.Equal(2, (await teacher.Get<List<ChildScoreResponse>>(mine)).Count);

        var tests = $"/classes/{school.ClassId}/tests";
        var test = new { title = "Test 1" };
        foreach (var person in new[] { school.HeadId, school.SubjectTeacherId, school.OtherTeacherId, school.ParentId })
            foreach (var step in new[] { "show", "hide" })
                await api.LoginAs(person, school.Id).Post($"{tests}/{step}", test).Is(HttpStatusCode.Forbidden);
        await teacher.Post($"{tests}/show", new { title = "Test 9" }).Is(HttpStatusCode.Conflict, "no hidden test");

        // A double press shows it once, with one alert for all subjects.
        answers = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => teacher.Post($"{tests}/show", test)));
        Assert.Single(answers, answer => answer.StatusCode == HttpStatusCode.OK);
        Assert.Equal("Ada: English 12/20, Maths 15.5/20",
            Assert.Single(await parent.Get<List<AlertResponse>>("/alerts")).Body);
        Assert.Equal(2, (await parent.Get<List<ChildScoreResponse>>(mine)).Count);
        Assert.All(await teacher.Get<List<TestResponse>>(tests), row => Assert.True(row.ParentsCanSee));

        await teacher.Post(tests, new
        {
            subjectId = school.MathsId, title = "Test 2", maxScore = 10,
            scores = new[] { new { studentId = school.PupilId, score = 9 } }
        }).Is(HttpStatusCode.OK);
        Assert.DoesNotContain(await parent.Get<List<ChildScoreResponse>>(mine), row => row.Title == "Test 2");
        Assert.Single(await parent.Get<List<AlertResponse>>("/alerts"));

        await teacher.Post($"{tests}/hide", test).Is(HttpStatusCode.OK);
        Assert.Empty(await parent.Get<List<ChildScoreResponse>>(mine));
        await using var db = api.OpenDatabase(school.Id);
        Assert.Equal(["ScoresHidden", "ScoresShown", "ScoresTyped", "ScoresUploaded"],
            await db.AuditLogs.Select(row => row.Action).OrderBy(action => action).ToListAsync(Stop));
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

    private static MultipartFormDataContent ExamForm(byte[] file, string? confirmCode = null)
    {
        var form = new MultipartFormDataContent { { new ByteArrayContent(file), "file", "exam.xlsx" } };
        if (confirmCode is not null)
            form.Add(new StringContent(confirmCode), "confirmCode");
        return form;
    }

    [Fact]
    public async Task The_head_chooses_the_subjects_of_each_class_and_the_templates_follow()
    {
        var school = await TestSchool.Create(api, Stop);
        var head = api.LoginAs(school.HeadId, school.Id);
        var teacher = api.LoginAs(school.TeacherId, school.Id);
        var other = api.LoginAs(school.OtherTeacherId, school.Id);
        var theirs = await TestSchool.Create(api, Stop);
        object Choose(params Guid[] subjectIds) => new { subjectIds };
        var url = $"/classes/{school.ClassId}/subjects";
        foreach (var person in new[] { school.ProprietorId, school.TeacherId, school.OfficeId })
            await api.LoginAs(person, school.Id).Put(url, Choose(school.MathsId)).Is(HttpStatusCode.Forbidden);
        await head.Put(url, Choose(theirs.MathsId)).Is(HttpStatusCode.BadRequest);
        await head.Put($"/classes/{theirs.ClassId}/subjects", Choose(school.MathsId)).Is(HttpStatusCode.NotFound);

        await head.Put(url, Choose(school.EnglishId)).Is(HttpStatusCode.Conflict, "Maths has a teacher");
        await head.Put(url, Choose(school.MathsId)).Is(HttpStatusCode.OK);

        async Task<XLWorkbook> Book(HttpClient client, Guid classId, string page) =>
            new(new MemoryStream(await client.GetByteArrayAsync($"/classes/{classId}/{page}", Stop)));
        foreach (var page in new[] { "score-template", "exam-template" })
        {
            using var mine = await Book(teacher, school.ClassId, page);
            using var second = await Book(other, school.OtherClassId, page);
            string[] notes = page == "exam-template" ? ["Comments and behaviour"] : [];
            Assert.Equal(["Maths", .. notes], mine.Worksheets.Select(sheet => sheet.Name));
            Assert.Equal("Ada A", mine.Worksheet("Maths").Cell(2, 1).GetString());
            Assert.Equal(["English", "Maths", .. notes], second.Worksheets.Select(sheet => sheet.Name));
            Assert.All(second.Worksheets, sheet => Assert.Equal("Ada B", sheet.Cell(2, 1).GetString()));
        }
        await teacher.Put($"/classes/{school.ClassId}/results/exam-scores", new
        {
            subjectId = school.EnglishId, scores = new[] { new { studentId = school.PupilId, score = 5 } }
        }).Is(HttpStatusCode.Forbidden);
        await head.Post($"/classes/{school.ClassId}/teachers", new { teacherId = school.OtherTeacherId, subjectId = school.EnglishId })
            .Is(HttpStatusCode.BadRequest, "does not do this subject");
        await head.Put(url, Choose()).Is(HttpStatusCode.OK);
        using var all = await Book(teacher, school.ClassId, "exam-template");
        Assert.Equal(3, all.Worksheets.Count);
    }

    [Fact]
    public async Task Exam_scores_can_be_uploaded_and_corrected_until_the_head_approves()
    {
        var school = await TestSchool.Create(api, Stop);
        var teacher = api.LoginAs(school.TeacherId, school.Id);
        var parent = api.LoginAs(school.ParentId, school.Id);
        var head = api.LoginAs(school.HeadId, school.Id);
        var url = $"/classes/{school.ClassId}/exam-uploads";
        async Task<byte[]> Filled(int score, string subject = "Maths")
        {
            using var book = new XLWorkbook(new MemoryStream(
                await teacher.GetByteArrayAsync($"/classes/{school.ClassId}/exam-template", Stop)));
            book.Worksheet(subject).Cell(2, 2).Value = score;
            using var file = new MemoryStream();
            book.SaveAs(file);
            return file.ToArray();
        }
        Task<ScorePreviewResponse> Check(HttpClient client, byte[] file) =>
            client.Post($"{url}/preview", ExamForm(file)).Read<ScorePreviewResponse>();

        // A file of test scores is not taken for the exam, and an exam score is out of 60.
        Assert.Equal(SheetProblem.WrongColumns, (await Check(teacher, Excel(("Maths", [["Ada A", 15]])))).Sheets[0].Problem);
        Assert.Equal(RowProblem.AboveMaximum, (await Check(teacher, await Filled(61))).Sheets
            .Single(sheet => sheet.SheetName == "Maths").Rows[0].Problem);
        Assert.Equal(0, (await Check(api.LoginAs(school.SubjectTeacherId, school.Id), await Filled(40, "English"))).RowsToSave);

        foreach (var score in new[] { 40, 50 })
        {
            var file = await Filled(score);
            var preview = await Check(teacher, file);
            Assert.Equal((1, 1), (preview.RowsToSave, preview.RowsToSkip));
            await teacher.Post(url, ExamForm(await Filled(score + 1), preview.ConfirmCode)).Is(HttpStatusCode.Conflict, "previewed");
            await teacher.Post(url, ExamForm(file, preview.ConfirmCode)).Is(HttpStatusCode.OK);
        }
        var line = Assert.Single(Assert.Single(
            await teacher.Get<List<TermResultResponse>>($"/classes/{school.ClassId}/results")).Lines);
        Assert.Equal(("Maths", 50m, "C"), (line.Subject, line.ExamScore!.Value, line.Grade));
        Assert.Empty(await parent.Get<List<AlertResponse>>("/alerts"));
        await head.Put($"/classes/{school.ClassId}/subjects", new { subjectIds = new[] { school.EnglishId } })
            .Is(HttpStatusCode.Conflict);

        await head.Post($"/classes/{school.ClassId}/results/approve").Is(HttpStatusCode.OK);
        var late = await Filled(55);
        await teacher.Post(url, ExamForm(late, (await Check(teacher, late)).ConfirmCode)).Is(HttpStatusCode.Conflict, "approved");
    }

    [Fact]
    public async Task The_exam_template_shows_the_test_scores_so_far()
    {
        var school = await TestSchool.Create(api, Stop);
        await AddPupils(school, "Bola");
        var teacher = api.LoginAs(school.TeacherId, school.Id);
        var bola = (await teacher.Get<List<StudentResponse>>($"/classes/{school.ClassId}/students")).Single(row => row.FirstName == "Bola").Id;
        Task Test(HttpClient client, Guid classId, Guid subjectId, string title, int maxScore, params (Guid Pupil, decimal Score)[] scores) =>
            client.Post($"/classes/{classId}/tests", new
            {
                subjectId, title, maxScore, scores = scores.Select(row => new { studentId = row.Pupil, score = row.Score })
            }).Is(HttpStatusCode.OK);
        await Test(teacher, school.ClassId, school.MathsId, "First CA", 20, (school.PupilId, 15.5m), (bola, 8));
        await Test(teacher, school.ClassId, school.MathsId, "Second CA", 10, (school.PupilId, 7));
        await Test(api.LoginAs(school.OtherTeacherId, school.Id), school.OtherClassId, school.MathsId, "Not ours", 10, (school.OtherClassPupilId, 1));

        async Task<XLWorkbook> Book(Guid person) => new(new MemoryStream(await api.LoginAs(person, school.Id)
            .GetByteArrayAsync($"/classes/{school.ClassId}/exam-template", Stop)));
        using var book = await Book(school.TeacherId);
        string[] Row(string sheet, int row) => [.. book.Worksheet(sheet).Row(row).Cells(1, 5).Select(cell => cell.GetString())];
        Assert.Equal(["Name", "First CA (out of 20)", "Second CA (out of 10)", "Tests (out of 40)", "Exam score"], Row("Maths", 1));
        Assert.Equal(["Ada A", "15.5", "7", "30", ""], Row("Maths", 2));
        // Bola missed the second test, so the total comes from the first one only, as in the results.
        Assert.Equal(["Bola Eze", "8", "", "16", ""], Row("Maths", 3));
        Assert.Equal(["Name", "Exam score", "", "", ""], Row("English", 1));
        using (var only = await Book(school.SubjectTeacherId))
            Assert.Equal(["Maths"], only.Worksheets.Select(sheet => sheet.Name));

        // Only the exam column is read. A test score that was changed in the file stays as it was.
        book.Worksheet("Maths").Cell(2, 2).Value = 1;
        book.Worksheet("Maths").Cell(2, 5).Value = 45;
        book.Worksheet("Maths").Cell(3, 5).Value = 30;
        using var file = new MemoryStream();
        book.SaveAs(file);
        var url = $"/classes/{school.ClassId}/exam-uploads";
        var preview = await teacher.Post($"{url}/preview", ExamForm(file.ToArray())).Read<ScorePreviewResponse>();
        Assert.Equal([45m, 30m], preview.Sheets.Single(sheet => sheet.SheetName == "Maths").Rows.Select(row => row.Score!.Value));
        await teacher.Post(url, ExamForm(file.ToArray(), preview.ConfirmCode)).Is(HttpStatusCode.OK);
        var results = await teacher.Get<List<TermResultResponse>>($"/classes/{school.ClassId}/results");
        Assert.Equal([(30m, 45m), (16m, 30m)], results.Select(row => (row.Lines.Single().TestTotal, row.Lines.Single().ExamScore!.Value)));
    }

    [Fact]
    public async Task A_pupil_who_changes_class_does_not_block_the_results_of_the_new_class()
    {
        var school = await TestSchool.Create(api, Stop);
        var head = api.LoginAs(school.HeadId, school.Id);
        var teacher = api.LoginAs(school.TeacherId, school.Id);
        var other = api.LoginAs(school.OtherTeacherId, school.Id);
        await head.Put($"/classes/{school.OtherClassId}/subjects", new { subjectIds = new[] { school.EnglishId } }).Is(HttpStatusCode.OK);
        await teacher.Post($"/classes/{school.ClassId}/tests", new
        {
            subjectId = school.MathsId, title = "Quiz", maxScore = 10, scores = new[] { new { studentId = school.PupilId, score = 7 } }
        }).Is(HttpStatusCode.OK);
        await teacher.Post($"/classes/{school.ClassId}/results/calculate").Is(HttpStatusCode.OK);
        await head.Post($"/classes/{school.OtherClassId}/enrolments", new { studentIds = new[] { school.PupilId } }).Is(HttpStatusCode.OK);

        await other.Put($"/classes/{school.OtherClassId}/results/exam-scores", new
        {
            subjectId = school.EnglishId,
            scores = new[] { school.PupilId, school.OtherClassPupilId }.Select(studentId => new { studentId, score = 30 })
        }).Is(HttpStatusCode.OK);

        await head.Post($"/classes/{school.OtherClassId}/results/approve").Is(HttpStatusCode.OK);
        Assert.All(await head.Get<List<TermResultResponse>>($"/classes/{school.OtherClassId}/results"),
            row => Assert.Equal("English", Assert.Single(row.Lines).Subject));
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
        await maths.Post($"/classes/{school.ClassId}/tests", Typed(school.MathsId)).Is(HttpStatusCode.OK);
        await api.LoginAs(school.TeacherId, school.Id).Post($"/classes/{school.ClassId}/tests", Typed(school.EnglishId))
            .Is(HttpStatusCode.OK);
        var test = Assert.Single(await maths.Get<List<TestResponse>>($"/classes/{school.ClassId}/tests"));
        Assert.Equal("Maths", test.Subject);
        await maths.Put($"/classes/{school.ClassId}/tests/{test.Id}/scores/{school.PupilId}", new { score = 11 })
            .Is(HttpStatusCode.BadRequest);
        await maths.Put($"/classes/{school.ClassId}/tests/{test.Id}/scores/{school.PupilId}", new { score = 8 })
            .Is(HttpStatusCode.OK);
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
