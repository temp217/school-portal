using System.Text;
using ClosedXML.Excel;

namespace SchoolPortal.Tests;

public class ReportCardTests(ApiFixture api)
{
    private const string Template = "/school/report-template";
    private static CancellationToken Stop => TestContext.Current.CancellationToken;

    private static MultipartFormDataContent File(byte[] bytes, string name, string? confirmCode = null)
    {
        var form = new MultipartFormDataContent { { new ByteArrayContent(bytes), "file", name } };
        if (confirmCode is not null)
            form.Add(new StringContent(confirmCode), "confirmCode");
        return form;
    }

    private static Task<HttpResponseMessage> Upload(HttpClient owner, string html) =>
        owner.PutAsync(Template, File(Encoding.UTF8.GetBytes(html), "ours.html"), Stop);

    private static async Task<XLWorkbook> ExamFile(HttpClient teacher, Guid classId) =>
        new(new MemoryStream(await teacher.GetByteArrayAsync($"/classes/{classId}/exam-template", Stop)));

    private static byte[] Bytes(XLWorkbook book)
    {
        // Not closed here, because the workbook keeps using it.
        var file = new MemoryStream();
        book.SaveAs(file);
        return file.ToArray();
    }

    [Fact]
    public async Task One_exam_file_fills_the_whole_report_card()
    {
        var school = await TestSchool.Create(api, Stop);
        var teacher = api.LoginAs(school.TeacherId, school.Id);
        var head = api.LoginAs(school.HeadId, school.Id);
        var parent = api.LoginAs(school.ParentId, school.Id);
        await using (var db = api.OpenDatabase(school.Id))
        {
            foreach (var (day, status) in new[] { (5, AttendanceStatus.Present), (6, AttendanceStatus.Late), (7, AttendanceStatus.Absent) })
            {
                var date = new DateOnly(2026, 10, day);
                db.Attendance.Add(new AttendanceRecord { StudentId = school.PupilId, ClassId = school.ClassId, Date = date, Status = status, MarkedById = school.TeacherId });
                db.RegisterConfirmations.Add(new RegisterConfirmation { ClassId = school.ClassId, Date = date, ConfirmedAt = DateTimeOffset.UtcNow, ConfirmedById = school.TeacherId });
            }
            // Not confirmed, so it does not count yet.
            db.Attendance.Add(new AttendanceRecord { StudentId = school.PupilId, ClassId = school.ClassId, Date = new DateOnly(2026, 10, 8), Status = AttendanceStatus.Absent, MarkedById = school.TeacherId });
            await db.SaveChangesAsync(Stop);
        }
        await head.Post("/terms", new { session = "2026/2027", name = "Second", startsOn = "2027-01-11", endsOn = "2027-04-01" }).Is(HttpStatusCode.OK);

        using var book = await ExamFile(teacher, school.ClassId);
        Assert.Equal(["English", "Maths", "Comments and behaviour"], book.Worksheets.Select(sheet => sheet.Name));
        var notes = book.Worksheet("Comments and behaviour");
        Assert.Equal("Punctuality (1 to 5)", notes.Cell(1, 2).GetString());
        book.Worksheet("Maths").Cell(2, 2).Value = 50;
        notes.Cell(2, 2).Value = 4;
        notes.Cell(2, 3).Value = 5;
        notes.Cell(2, 7).Value = "Kind & <b>bright</b> {{HeadComment}}";
        var url = $"/classes/{school.ClassId}/exam-uploads";
        // Made once, because Excel files have the time in them, and only the previewed file can be saved.
        var first = Bytes(book);
        var preview = await teacher.Post($"{url}/preview", File(first, "exam.xlsx")).Read<ScorePreviewResponse>();
        Assert.Equal((1, null), (preview.RowsToSave, preview.Notes!.Problem));
        Assert.Equal(2, Assert.Single(preview.Notes.Rows).Ratings.Count);
        var saved = await teacher.Post(url, File(first, "exam.xlsx", preview.ConfirmCode)).Read<ExamFileSavedResponse>();
        Assert.Equal(1, saved.NotesSaved);

        // Downloading it again shows what is saved. A file with only notes in it is fine too.
        using var again = await ExamFile(teacher, school.ClassId);
        notes = again.Worksheet("Comments and behaviour");
        Assert.Equal((4, "Kind & <b>bright</b> {{HeadComment}}"), (notes.Cell(2, 2).GetValue<int>(), notes.Cell(2, 7).GetString()));
        notes.Cell(2, 2).Value = 3;
        var second = Bytes(again);
        preview = await teacher.Post($"{url}/preview", File(second, "exam.xlsx")).Read<ScorePreviewResponse>();
        await teacher.Post(url, File(second, "exam.xlsx", preview.ConfirmCode)).Is(HttpStatusCode.OK);
        await head.Put($"/classes/{school.ClassId}/results/{school.PupilId}/head-comment", new { comment = "Promoted" }).Is(HttpStatusCode.OK);

        var result = Assert.Single(await teacher.Get<List<TermResultResponse>>($"/classes/{school.ClassId}/results"));
        Assert.Equal([new("Neatness", 5), new BehaviourResponse("Punctuality", 3)], result.Behaviour);
        var report = $"/students/{school.PupilId}/results/{result.TermId}/report";
        var draft = await teacher.Get<ReportCardResponse>(report);
        Assert.Contains("DRAFT", draft.Html);
        Assert.Equal(HttpStatusCode.NotFound, await parent.Status(report));
        // A subject teacher may open the child, but not a draft.
        Assert.Equal(HttpStatusCode.NotFound, await api.LoginAs(school.SubjectTeacherId, school.Id).Status(report));

        await head.Post($"/classes/{school.ClassId}/results/approve").Is(HttpStatusCode.OK);
        await head.Post($"/classes/{school.ClassId}/results/release").Is(HttpStatusCode.OK);
        var final = await parent.Get<ReportCardResponse>(report);
        Assert.Equal("Ada A First term 2026-2027", final.FileName);
        Assert.DoesNotContain("DRAFT", final.Html);
        Assert.DoesNotContain("{{H", final.Html.Replace("{{HeadComment}}", ""));
        foreach (var expected in new[]
        {
            "<td>Ada A</td>", "<td>Primary 5 A</td>", "<td>Maths</td>", ">50</td>", "<strong>C</strong>", ">3</td>", ">5</td>",
            "2 (1 late, 1 absent)", "11 January 2027", "Promoted", "Teacher<br>",
            // What people type is text, and never part of the page.
            "Kind &amp; &lt;b&gt;bright&lt;/b&gt; {{HeadComment}}"
        })
            Assert.Contains(expected, final.Html);

        // Approved results are locked for comments in a file as well.
        preview = await teacher.Post($"{url}/preview", File(first, "exam.xlsx")).Read<ScorePreviewResponse>();
        await teacher.Post(url, File(first, "exam.xlsx", preview.ConfirmCode)).Is(HttpStatusCode.Conflict, "approved");
    }

    [Fact]
    public async Task Wrong_notes_are_explained_and_only_the_class_teacher_saves_them()
    {
        var school = await TestSchool.Create(api, Stop);
        var teacher = api.LoginAs(school.TeacherId, school.Id);
        var url = $"/classes/{school.ClassId}/exam-uploads/preview";
        async Task<NotesPreview> Check(HttpClient client, XLWorkbook book) =>
            (await client.Post(url, File(Bytes(book), "exam.xlsx")).Read<ScorePreviewResponse>()).Notes!;

        using var book = await ExamFile(teacher, school.ClassId);
        var notes = book.Worksheet("Comments and behaviour");
        Assert.Empty((await Check(teacher, book)).Rows);
        foreach (var wrong in new object[] { 6, 0, 2.5, "good" })
        {
            notes.Cell(2, 3).Value = XLCellValue.FromObject(wrong);
            Assert.Equal(RowProblem.WrongRating, Assert.Single((await Check(teacher, book)).Rows).Problem);
        }
        notes.Cell(2, 3).Value = 5;
        notes.Cell(3, 1).Value = "Nobody Here";
        notes.Cell(3, 7).Value = "Who?";
        Assert.Equal([null, RowProblem.UnknownName], (await Check(teacher, book)).Rows.Select(row => row.Problem));
        Assert.Equal(SheetProblem.NotYourSubject, (await Check(api.LoginAs(school.SubjectTeacherId, school.Id), book)).Problem);
        notes.Cell(1, 3).Value = "Something else";
        Assert.Equal(SheetProblem.WrongColumns, (await Check(teacher, book)).Problem);
    }

    [Fact]
    public async Task The_proprietor_uploads_the_schools_own_template()
    {
        var school = await TestSchool.Create(api, Stop);
        var owner = api.LoginAs(school.ProprietorId, school.Id);
        Assert.Null((await owner.Get<ReportTemplateResponse>(Template)).FileName);
        var sample = await owner.GetStringAsync($"{Template}/file", Stop);
        Assert.Null(ReportFiller.ProblemWith(sample));
        Assert.Contains("Ada Example", (await owner.Get<ReportCardResponse>($"{Template}/preview")).Html);

        const string ours = "<meta http-equiv=refresh content='0;url=https://bad.test'><h1>Our card</h1> {{ studentname }} <ul>{{#Subjects}}<li>{{Subject}}: {{Grade}} for {{StudentName}}</li>{{/Subjects}}</ul>";
        Assert.Equal("ours.html", (await (await Upload(owner, ours)).Read<ReportTemplateResponse>()).FileName);
        var page = (await owner.Get<ReportCardResponse>($"{Template}/preview")).Html;
        Assert.Contains("<h1>Our card</h1> Ada Example", page);
        Assert.Contains("<li>English: ", page);
        Assert.Contains(" for Ada Example</li><li>Maths: ", page);
        // Nothing in a template can run, load or lead to another website.
        Assert.Contains("default-src 'none'", page);
        Assert.DoesNotContain("bad.test", page);
        Assert.Equal(ours, await owner.GetStringAsync($"{Template}/file", Stop));

        foreach (var person in new[] { school.HeadId, school.OfficeId, school.TeacherId, school.ParentId })
        {
            Assert.Equal(HttpStatusCode.Forbidden, await api.LoginAs(person, school.Id).Status(Template));
            await Upload(api.LoginAs(person, school.Id), ours).Is(HttpStatusCode.Forbidden);
        }
        var other = await TestSchool.Create(api, Stop);
        Assert.Null((await api.LoginAs(other.ProprietorId, other.Id).Get<ReportTemplateResponse>(Template)).FileName);

        await Upload(owner, "<p>New {{StudentName}}</p>").Is(HttpStatusCode.OK);
        await owner.Delete(Template).Is(HttpStatusCode.OK);
        Assert.Equal(sample, await owner.GetStringAsync($"{Template}/file", Stop));
    }

    [Fact]
    public async Task The_logo_is_inside_the_page()
    {
        var school = await TestSchool.Create(api, Stop);
        var owner = api.LoginAs(school.ProprietorId, school.Id);
        byte[] logo = [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];
        await owner.PutAsync("/school/logo", File(logo, "logo.png"), Stop).Is(HttpStatusCode.OK);
        var page = (await owner.Get<ReportCardResponse>($"{Template}/preview")).Html;
        Assert.Contains($"<img src=\"data:image/png;base64,{Convert.ToBase64String(logo)}\"", page);
        Assert.DoesNotContain("files.test", page);

        // A logo that is missing in the storage does not stop the report card.
        foreach (var key in api.Files.Saved.Keys.Where(key => api.Files.Saved.TryGetValue(key, out var file) && file.Bytes.SequenceEqual(logo)))
            api.Files.Saved.TryRemove(key, out _);
        Assert.DoesNotContain("<img", (await owner.Get<ReportCardResponse>($"{Template}/preview")).Html);
    }

    [Theory]
    [InlineData("<p>{{StudentNam}}</p>", "does not know the blank {{StudentNam}}")]
    [InlineData("<p>Hello</p>", "no {{StudentName}}")]
    [InlineData("<p>{{StudentName}} {{Grade}}</p>", "must be between {{#Subjects}}")]
    [InlineData("<p>{{StudentName}} {{#Subjects}}{{Subject}}</p>", "not complete")]
    [InlineData("<p>{{StudentName} {{StudentName}}</p>", "not complete")]
    [InlineData("<p>{{StudentName}} {{#Fees}}x{{/Fees}}</p>", "does not know the part")]
    [InlineData("<p>{{StudentName}}</p><script>x()</script>", "contains <script>")]
    [InlineData("<p>{{StudentName}}</p><img alt=x src='https://x.test/a.png'>", "picture from the internet")]
    [InlineData("PK just text", "not an HTML file")]
    public async Task A_template_with_a_mistake_is_explained(string html, string message)
    {
        var school = await TestSchool.Create(api, Stop);
        var response = await Upload(api.LoginAs(school.ProprietorId, school.Id), html);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(message, (await response.Envelope<object>()).Message);
    }
}
