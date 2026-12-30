namespace SchoolPortal.Tests;

public class MoveUpTests(ApiFixture api)
{
    private static CancellationToken Stop => TestContext.Current.CancellationToken;

    private static async Task StartTerm(HttpClient head, string session, string name, string startsOn, string endsOn)
    {
        var term = await head.Post("/terms", new { session, name, startsOn, endsOn }).Read<TermResponse>();
        await head.Post($"/terms/{term.Id}/make-current").Is(HttpStatusCode.OK);
    }

    private static async Task<Guid> Pupil(HttpClient teacher, Guid classId, string name) =>
        (await teacher.Post($"/classes/{classId}/students", new { admissionNo = name, firstName = name, lastName = "Eze" })
            .Read<StudentResponse>()).Id;

    [Fact]
    public async Task The_head_moves_each_class_up_in_the_new_school_year()
    {
        var school = await TestSchool.Create(api, Stop);
        var head = api.LoginAs(school.HeadId, school.Id);
        var teacher = api.LoginAs(school.TeacherId, school.Id);
        var bola = await Pupil(teacher, school.ClassId, "Bola");
        var chidi = await Pupil(teacher, school.ClassId, "Chidi");
        var gone = await Pupil(teacher, school.ClassId, "Gone");
        await head.Post($"/students/{gone}/leave").Is(HttpStatusCode.OK);
        var url = $"/classes/{school.ClassId}/move-up";
        var up = new { toClassId = (Guid?)school.OtherClassId, repeatingIds = new[] { bola } };

        await head.Post(url, up).Is(HttpStatusCode.Conflict, "new school year");
        await StartTerm(head, "2026/2027", "Second", "2027-01-05", "2027-04-01");
        await head.Post(url, up).Is(HttpStatusCode.Conflict, "new school year");
        await head.Post($"/classes/{school.ClassId}/enrolments", new { studentIds = new[] { school.PupilId, bola, chidi } }).Is(HttpStatusCode.OK);
        await head.Post($"/classes/{school.OtherClassId}/enrolments", new { studentIds = new[] { school.OtherClassPupilId } }).Is(HttpStatusCode.OK);
        await StartTerm(head, "2027/2028", "First", "2027-09-14", "2027-12-18");

        // Chidi was put in a class by hand, so he stays there.
        await head.Post($"/classes/{school.ClassId}/enrolments", new { studentIds = new[] { chidi } }).Is(HttpStatusCode.OK);
        var list = await head.Get<MoveUpListResponse>(url);
        Assert.Equal("2026/2027 Second", list.LastTerm);
        Assert.Equal([("Ada", null), ("Bola", null), ("Chidi", "Primary 5 A")], list.Pupils.Select(row => (row.FirstName, row.NewClassName)));

        await head.Post(url, new { repeatingIds = Array.Empty<Guid>() }).Is(HttpStatusCode.BadRequest, "next class");
        await head.Post(url, up with { toClassId = school.ClassId }).Is(HttpStatusCode.BadRequest);
        await head.Post(url, up with { repeatingIds = [school.OtherClassPupilId] }).Is(HttpStatusCode.BadRequest);
        foreach (var person in new[] { school.ProprietorId, school.OfficeId, school.TeacherId })
            await api.LoginAs(person, school.Id).Post(url, up).Is(HttpStatusCode.Forbidden);
        var otherSchool = await TestSchool.Create(api, Stop);
        await head.Post(url, up with { toClassId = otherSchool.ClassId }).Is(HttpStatusCode.BadRequest);
        await api.LoginAs(otherSchool.HeadId, otherSchool.Id).Post(url, new { finished = true, repeatingIds = Array.Empty<Guid>() }).Is(HttpStatusCode.NotFound);

        Assert.Equal(new MovedUpResponse(1, 1, 0, 1), await head.Post(url, up).Read<MovedUpResponse>());
        Assert.Equal(new MovedUpResponse(0, 0, 0, 3), await head.Post(url, up).Read<MovedUpResponse>());
        Assert.Equal(["Ada"], await Names(school.OtherClassId));
        Assert.Equal(["Bola", "Chidi"], await Names(school.ClassId));

        // The pupils who just came up are not in the list of the class they came to.
        var last = $"/classes/{school.OtherClassId}/move-up";
        Assert.Equal(school.OtherClassPupilId, Assert.Single((await head.Get<MoveUpListResponse>(last)).Pupils).Id);
        Assert.Equal(new MovedUpResponse(0, 0, 1, 0),
            await head.Post(last, new { finished = true, repeatingIds = Array.Empty<Guid>() }).Read<MovedUpResponse>());
        var finished = await head.Get<StudentResponse>($"/students/{school.OtherClassPupilId}");
        Assert.Equal((StudentStatus.Finished, null, null), (finished.Status, finished.ClassId, finished.CardCode));

        // A mistake can be put right.
        await teacher.Post($"/students/{school.OtherClassPupilId}/return").Is(HttpStatusCode.Forbidden);
        await head.Post($"/students/{school.OtherClassPupilId}/return").Is(HttpStatusCode.OK);
        await head.Post($"/classes/{school.ClassId}/enrolments", new { studentIds = new[] { school.OtherClassPupilId } }).Is(HttpStatusCode.OK);
        Assert.NotNull((await head.Get<StudentResponse>($"/students/{school.OtherClassPupilId}")).CardCode);

        await using var db = api.OpenDatabase(school.Id);
        Assert.Equal(2, await db.AuditLogs.CountAsync(row => row.Action == "ClassMovedUp", Stop));

        async Task<IEnumerable<string>> Names(Guid classId) =>
            (await head.Get<List<StudentResponse>>($"/classes/{classId}/students")).Select(row => row.FirstName);
    }
}
