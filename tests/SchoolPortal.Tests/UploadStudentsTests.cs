using ClosedXML.Excel;

namespace SchoolPortal.Tests;

public class UploadStudentsTests(ApiFixture api)
{
    private static CancellationToken Stop => TestContext.Current.CancellationToken;

    /// <summary>Fills in the real template, as a teacher does.</summary>
    private static byte[] Fill(byte[] template, params object?[][] rows)
    {
        using var book = new XLWorkbook(new MemoryStream(template));
        foreach (var (row, values) in rows.Index())
            foreach (var (column, value) in values.Index())
                book.Worksheet(1).Cell(row + 2, column + 1).Value = XLCellValue.FromObject(value);
        using var file = new MemoryStream();
        book.SaveAs(file);
        return file.ToArray();
    }

    private static MultipartFormDataContent Form(byte[] file, string? confirmCode = null)
    {
        var form = new MultipartFormDataContent { { new ByteArrayContent(file), "file", "pupils.xlsx" } };
        if (confirmCode is not null)
            form.Add(new StringContent(confirmCode), "confirmCode");
        return form;
    }

    private static string Url(Guid classId) => $"/classes/{classId}/student-uploads";

    private static Task<byte[]> Template(HttpClient teacher, TestSchool school) =>
        teacher.GetByteArrayAsync($"/classes/{school.ClassId}/student-template", Stop);

    [Fact]
    public async Task A_teacher_fills_the_template_and_every_pupil_joins_the_class()
    {
        var school = await TestSchool.Create(api, Stop);
        var teacher = api.LoginAs(school.TeacherId, school.Id);
        var url = Url(school.ClassId);
        var file = Fill(await Template(teacher, school),
            ["001", " Amaka ", "Nwosu", "Female", "5/1/2017"],
            ["002", "Bayo", "Ade", "m", new DateTime(2016, 3, 9)],
            [],
            ["003", "Chi", "Obi"],
            ["a", "ADA", "A"]);

        var preview = await teacher.Post($"{url}/preview", Form(file)).Read<StudentUploadPreviewResponse>();

        Assert.Equal((true, 3, 1, 0), (preview.CanSave, preview.PupilsToAdd, preview.AlreadyAdded, preview.RowsWithProblems));
        Assert.Equal([2, 3, 5, 6], preview.Rows.Select(row => row.Row));
        Assert.Single(await teacher.Get<List<StudentResponse>>($"/classes/{school.ClassId}/students"));

        // A double press adds the pupils once.
        var answers = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ =>
            teacher.Post(url, Form(file, preview.ConfirmCode))));
        var saved = await Assert.Single(answers, row => row.StatusCode == HttpStatusCode.OK).Read<StudentsSavedResponse>();
        Assert.Equal(new StudentsSavedResponse(3, 1), saved);
        Assert.Equal(2, answers.Count(row => row.StatusCode == HttpStatusCode.Conflict));

        var pupils = await teacher.Get<List<StudentResponse>>($"/classes/{school.ClassId}/students");
        Assert.Equal(4, pupils.Count);
        var amaka = pupils.Single(row => row.AdmissionNo == "001");
        Assert.Equal(("Amaka", "Nwosu", Gender.Female, new DateOnly(2017, 1, 5)),
            (amaka.FirstName, amaka.LastName, amaka.Gender, amaka.DateOfBirth));
        var bayo = pupils.Single(row => row.AdmissionNo == "002");
        Assert.Equal((Gender.Male, new DateOnly(2016, 3, 9)), (bayo.Gender, bayo.DateOfBirth));
        Assert.Equal(4, pupils.Select(row => row.CardCode).Where(code => code is not null).Distinct().Count());
        await teacher.Post(url, Form(file, preview.ConfirmCode)).Is(HttpStatusCode.Conflict, "no new pupils");
    }

    [Fact]
    public async Task Saving_a_big_file_many_times_at_once_adds_each_pupil_once()
    {
        var school = await TestSchool.Create(api, Stop);
        var teacher = api.LoginAs(school.TeacherId, school.Id);
        var url = Url(school.ClassId);
        var file = Fill(await Template(teacher, school),
            [.. Enumerable.Range(1, 60).Select(number => new object?[] { $"N{number}", "Pupil", $"Number {number}" })]);
        var code = (await teacher.Post($"{url}/preview", Form(file)).Read<StudentUploadPreviewResponse>()).ConfirmCode;

        var answers = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => teacher.Post(url, Form(file, code))));

        Assert.Single(answers, row => row.StatusCode == HttpStatusCode.OK);
        foreach (var answer in answers.Where(row => row.StatusCode != HttpStatusCode.OK))
            await answer.Is(HttpStatusCode.Conflict, "no new pupils");
        Assert.Equal(61, (await teacher.Get<List<StudentResponse>>($"/classes/{school.ClassId}/students")).Count);
    }

    [Fact]
    public async Task One_wrong_row_stops_the_whole_file_and_every_problem_is_shown()
    {
        var school = await TestSchool.Create(api, Stop);
        var teacher = api.LoginAs(school.TeacherId, school.Id);
        var url = Url(school.ClassId);
        var file = Fill(await Template(teacher, school),
            ["001", "Good", "Row"],
            ["", "", "Obi", "Boy", "31/02/2017"],
            ["x1", "One", ""],
            ["X1", "Two", "Same", "", "01/01/2099"],
            ["B", "Not", "Ada"],
            [new string('9', 41), new string('n', 201), "Long"],
            ["005", "Only", "Year", "", 2017]);

        var preview = await teacher.Post($"{url}/preview", Form(file)).Read<StudentUploadPreviewResponse>();

        PupilProblem[][] expected =
        [
            [],
            [PupilProblem.MissingAdmissionNo, PupilProblem.MissingFirstName, PupilProblem.WrongGender, PupilProblem.WrongDateOfBirth],
            [PupilProblem.MissingLastName, PupilProblem.RepeatedAdmissionNo],
            [PupilProblem.WrongDateOfBirth, PupilProblem.RepeatedAdmissionNo],
            [PupilProblem.AdmissionNoUsedByAnother],
            [PupilProblem.AdmissionNoTooLong, PupilProblem.NameTooLong],
            [PupilProblem.WrongDateOfBirth]
        ];
        Assert.Equal(expected, preview.Rows.Select(row => row.Problems.ToArray()));
        Assert.Equal((false, 1, 6), (preview.CanSave, preview.PupilsToAdd, preview.RowsWithProblems));
        await teacher.Post(url, Form(file, preview.ConfirmCode)).Is(HttpStatusCode.Conflict, "Some rows have a problem");
        Assert.Single(await teacher.Get<List<StudentResponse>>($"/classes/{school.ClassId}/students"));
    }

    [Fact]
    public async Task Only_the_previewed_file_with_the_right_columns_is_saved()
    {
        var school = await TestSchool.Create(api, Stop);
        var teacher = api.LoginAs(school.TeacherId, school.Id);
        var url = Url(school.ClassId);
        var template = await Template(teacher, school);
        var file = Fill(template, ["001", "Amaka", "Nwosu"]);
        var code = (await teacher.Post($"{url}/preview", Form(file)).Read<StudentUploadPreviewResponse>()).ConfirmCode;

        await teacher.Post(url, Form(Fill(template, ["002", "Bayo", "Ade"]), code)).Is(HttpStatusCode.Conflict, "previewed");
        await teacher.Post($"{url}/preview", Form("not excel"u8.ToArray())).Is(HttpStatusCode.BadRequest, ".xlsx");
        using var book = new XLWorkbook();
        book.AddWorksheet("Maths").Cell(1, 1).Value = "Name";
        using var other = new MemoryStream();
        book.SaveAs(other);
        await teacher.Post($"{url}/preview", Form(other.ToArray())).Is(HttpStatusCode.BadRequest, "Admission number");
        Assert.False((await teacher.Post($"{url}/preview", Form(template)).Read<StudentUploadPreviewResponse>()).CanSave);
    }

    [Fact]
    public async Task Only_the_class_teacher_can_upload_and_schools_stay_apart()
    {
        var school = await TestSchool.Create(api, Stop);
        var theirs = await TestSchool.Create(api, Stop);
        var teacher = api.LoginAs(school.TeacherId, school.Id);
        var file = Fill(await Template(teacher, school), ["001", "Amaka", "Nwosu"]);
        var code = (await teacher.Post($"{Url(school.ClassId)}/preview", Form(file)).Read<StudentUploadPreviewResponse>()).ConfirmCode;

        foreach (var person in new[] { school.OtherTeacherId, school.SubjectTeacherId, school.ParentId, school.ProprietorId,
            school.HeadId, school.OfficeId, school.GateId, theirs.TeacherId })
        {
            var client = api.LoginAs(person, person == theirs.TeacherId ? theirs.Id : school.Id);
            Assert.Equal(HttpStatusCode.Forbidden, await client.Status($"/classes/{school.ClassId}/student-template"));
            await client.Post($"{Url(school.ClassId)}/preview", Form(file)).Is(HttpStatusCode.Forbidden);
            await client.Post(Url(school.ClassId), Form(file, code)).Is(HttpStatusCode.Forbidden);
        }

        // The same admission number in another school is not in the way, and is never mentioned.
        var other = api.LoginAs(theirs.TeacherId, theirs.Id);
        foreach (var (client, classId) in new[] { (teacher, school.ClassId), (other, theirs.ClassId) })
        {
            var preview = await client.Post($"{Url(classId)}/preview", Form(file)).Read<StudentUploadPreviewResponse>();
            Assert.Equal((true, 0), (preview.CanSave, preview.AlreadyAdded));
            await client.Post(Url(classId), Form(file, preview.ConfirmCode)).Is(HttpStatusCode.OK);
        }
        Assert.Equal(2, (await other.Get<List<StudentResponse>>($"/classes/{theirs.ClassId}/students")).Count);
    }
}
