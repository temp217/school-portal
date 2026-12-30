using System.Net.Http.Headers;

namespace SchoolPortal.Tests;

public class SchoolTests(ApiFixture api)
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];
    private static CancellationToken Stop => TestContext.Current.CancellationToken;

    private static MultipartFormDataContent Photo(byte[] bytes)
    {
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        return new MultipartFormDataContent { { file, "file", "photo.png" }, { new StringContent("At play"), "caption" } };
    }

    [Fact]
    public async Task The_head_sets_up_terms_subjects_classes_and_teachers()
    {
        var school = await TestSchool.Create(api, Stop);
        var head = api.LoginAs(school.HeadId, school.Id);
        var term = await head.Post("/terms", new
        {
            session = "2026/2027", name = "Second", startsOn = "2027-01-11", endsOn = "2027-04-09"
        }).Read<TermResponse>();
        await head.Post($"/terms/{term.Id}/make-current").Is(HttpStatusCode.OK);
        Assert.Equal(term.Id, (await head.Get<List<TermResponse>>("/terms")).Single(row => row.IsCurrent).Id);

        await head.Post("/subjects", new { name = "maths" }).Is(HttpStatusCode.Conflict);
        await head.Post("/subjects", new { name = "A/B" }).Is(HttpStatusCode.BadRequest);
        var science = await head.Post("/subjects", new { name = "Science" }).Read<SubjectResponse>();
        var room = await head.Post("/classes", new { name = "Primary 6" }).Read<ClassResponse>();
        await head.Post("/classes", new { name = "Primary 6" }).Is(HttpStatusCode.Conflict, "already exists");
        await head.Post($"/classes/{room.Id}/teachers", new { teacherId = school.ParentId }).Is(HttpStatusCode.BadRequest);
        await head.Post($"/classes/{room.Id}/teachers", new { teacherId = school.TeacherId, subjectId = science.Id })
            .Is(HttpStatusCode.OK);
        await head.Post($"/classes/{room.Id}/enrolments", new { studentIds = new[] { school.PupilId } })
            .Is(HttpStatusCode.OK);

        Assert.Equal(school.PupilId, Assert.Single(
            await head.Get<List<StudentResponse>>($"/classes/{room.Id}/students")).Id);
        // The teacher can now see the class, but is not its class teacher.
        var teacher = api.LoginAs(school.TeacherId, school.Id);
        Assert.Equal(HttpStatusCode.OK, await teacher.Status($"/classes/{room.Id}/students"));
        await teacher.Post($"/classes/{room.Id}/students",
            new { admissionNo = "9", firstName = "A", lastName = "B" }).Is(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task A_new_term_copies_the_teachers_and_the_class_teacher_picks_the_pupils()
    {
        var school = await TestSchool.Create(api, Stop);
        var owner = api.LoginAs(school.ProprietorId, school.Id);
        var teacher = api.LoginAs(school.TeacherId, school.Id);
        var other = api.LoginAs(school.OtherTeacherId, school.Id);
        var first = (await owner.Get<List<TermResponse>>("/terms")).Single();
        var second = await owner.Post("/terms", new
        {
            session = "2026/2027", name = "Second", startsOn = "2027-01-11", endsOn = "2027-04-09"
        }).Read<TermResponse>();
        await owner.Post($"/terms/{second.Id}/make-current").Is(HttpStatusCode.OK);

        // Everybody still teaches the same, and the classes are empty.
        var room = (await owner.Get<List<ClassResponse>>("/classes")).Single(row => row.Id == school.ClassId);
        Assert.Equal(new[] { school.TeacherId, school.SubjectTeacherId }.Order(), room.Teachers.Select(row => row.TeacherId).Order());
        Assert.Empty(await teacher.Get<List<StudentResponse>>($"/classes/{school.ClassId}/students"));
        var free = await teacher.Get<List<UnplacedStudentResponse>>($"/classes/{school.ClassId}/unplaced-students");
        Assert.Equal([(school.PupilId, true, "Primary 5 A"), (school.OtherClassPupilId, false, "Primary 5 B")],
            free.Select(row => (row.Id, row.WasInThisClass, row.LastClassName!)));

        var pick = new { studentIds = new[] { school.PupilId } };
        await teacher.Post($"/classes/{school.ClassId}/enrolments", pick).Is(HttpStatusCode.OK);
        await other.Post($"/classes/{school.OtherClassId}/enrolments", pick).Is(HttpStatusCode.Conflict, "Ask the head");
        Assert.Equal(school.OtherClassPupilId, Assert.Single(await other.Get<List<UnplacedStudentResponse>>(
            $"/classes/{school.OtherClassId}/unplaced-students")).Id);
        await api.LoginAs(school.SubjectTeacherId, school.Id).Post($"/classes/{school.ClassId}/enrolments", pick)
            .Is(HttpStatusCode.Forbidden);
        await api.LoginAs(school.HeadId, school.Id).Post($"/classes/{school.OtherClassId}/enrolments", pick)
            .Is(HttpStatusCode.OK);

        // A change in this term leaves the last one alone, and going back does not copy again.
        var assignment = room.Teachers.Single(row => row.TeacherId == school.TeacherId);
        await owner.Delete($"/classes/{school.ClassId}/teachers/{assignment.Id}").Is(HttpStatusCode.OK);
        await teacher.Post($"/classes/{school.ClassId}/students",
            new { admissionNo = "9", firstName = "A", lastName = "B" }).Is(HttpStatusCode.Forbidden);
        await owner.Post($"/terms/{first.Id}/make-current").Is(HttpStatusCode.OK);
        Assert.Single(await teacher.Get<List<ClassResponse>>("/classes"));
        await owner.Post($"/terms/{second.Id}/make-current").Is(HttpStatusCode.OK);
        Assert.Empty(await teacher.Get<List<ClassResponse>>("/classes"));
    }

    [Fact]
    public async Task The_proprietor_looks_at_pupils_but_does_not_change_them()
    {
        var school = await TestSchool.Create(api, Stop);
        var owner = api.LoginAs(school.ProprietorId, school.Id);
        foreach (var page in new[] { "/students", $"/students/{school.PupilId}", $"/classes/{school.ClassId}/students",
            $"/classes/{school.ClassId}/tests", $"/classes/{school.ClassId}/results" })
            Assert.Equal(HttpStatusCode.OK, await owner.Status(page));

        await owner.Post("/subjects", new { name = "Science" }).Is(HttpStatusCode.Forbidden);
        await owner.Put($"/subjects/{school.MathsId}", new { name = "Math" }).Is(HttpStatusCode.Forbidden);
        await owner.Post("/notices", new { title = "A", body = "x" }).Is(HttpStatusCode.Forbidden);
        await owner.Post($"/students/{school.PupilId}/leave").Is(HttpStatusCode.Forbidden);
        await owner.Post($"/students/{school.PupilId}/card-code").Is(HttpStatusCode.Forbidden);
        await owner.Post($"/classes/{school.ClassId}/students", new { admissionNo = "9", firstName = "A", lastName = "B" })
            .Is(HttpStatusCode.Forbidden);
        await owner.Post($"/classes/{school.OtherClassId}/enrolments", new { studentIds = new[] { school.PupilId } })
            .Is(HttpStatusCode.Forbidden);
        var room = await owner.Post("/classes", new { name = "Primary 1" }).Read<ClassResponse>();
        await owner.Post($"/classes/{room.Id}/teachers", new { teacherId = school.TeacherId }).Is(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_term_id_from_another_school_does_not_switch_off_the_current_term()
    {
        var mine = await TestSchool.Create(api, Stop);
        var head = api.LoginAs(mine.HeadId, mine.Id);

        await head.Post($"/terms/{Guid.NewGuid()}/make-current").Is(HttpStatusCode.NotFound);

        Assert.Single(await head.Get<List<TermResponse>>("/terms"), row => row.IsCurrent);
    }

    [Fact]
    public async Task A_class_teacher_adds_and_corrects_a_pupil()
    {
        var school = await TestSchool.Create(api, Stop);
        var teacher = api.LoginAs(school.TeacherId, school.Id);
        var body = new { admissionNo = "S-9", firstName = "Tobi", lastName = "Ade", gender = "Male" };

        var pupil = await teacher.Post($"/classes/{school.ClassId}/students", body).Read<StudentResponse>();

        Assert.Equal((school.ClassId, "Primary 5 A"), (pupil.ClassId!.Value, pupil.ClassName));
        Assert.NotNull(pupil.CardCode);
        await teacher.Post($"/classes/{school.ClassId}/students", body).Is(HttpStatusCode.Conflict);
        await teacher.Put($"/students/{pupil.Id}", body with { firstName = "Tobias" }).Is(HttpStatusCode.OK);
        Assert.Equal("Tobias", (await teacher.Get<StudentResponse>($"/students/{pupil.Id}")).FirstName);
        Assert.Single(await api.LoginAs(school.OfficeId, school.Id).Get<List<StudentResponse>>("/students?search=tobias"));
    }

    [Fact]
    public async Task Photos_open_with_a_short_link_and_hidden_ones_are_hidden()
    {
        var school = await TestSchool.Create(api, Stop);
        var teacher = api.LoginAs(school.TeacherId, school.Id);
        var parent = api.LoginAs(school.ParentId, school.Id);
        var url = $"/students/{school.PupilId}/photos";
        await teacher.Post(url, Photo("<script>"u8.ToArray())).Is(HttpStatusCode.BadRequest);
        await parent.Post(url, Photo(Png)).Is(HttpStatusCode.Forbidden);
        var photo = await teacher.Post(url, Photo(Png)).Read<PhotoResponse>();

        var seen = Assert.Single(await parent.Get<List<PhotoResponse>>(url));
        Assert.Equal("At play", seen.Caption);
        Assert.Equal(Png, await api.CreateClient().GetByteArrayAsync(seen.Link, Stop));
        Assert.Equal(HttpStatusCode.NotFound, await api.CreateClient().Status(seen.Link[..^3] + "abc"));

        await teacher.Put($"{url}/{photo.Id}", new { isHidden = true, isMain = true }).Is(HttpStatusCode.OK);
        Assert.Empty(await parent.Get<List<PhotoResponse>>(url));
        Assert.True(Assert.Single(await teacher.Get<List<PhotoResponse>>(url)).IsMain);
    }
}
