namespace SchoolPortal.Tests;

public class AttendanceTests(ApiFixture api)
{
    private static CancellationToken Stop => TestContext.Current.CancellationToken;
    private DateOnly Today => api.Services.GetRequiredService<SchoolPortal.Api.Shared.SchoolClock>().Today;

    private async Task<string> CardOf(TestSchool school)
    {
        await using var db = api.OpenDatabase(school.Id);
        return (await db.Students.SingleAsync(row => row.Id == school.PupilId, Stop)).CardCode!;
    }

    [Fact]
    public async Task A_scan_alerts_the_parent_once()
    {
        var school = await TestSchool.Create(api, Stop);
        var gate = api.LoginAs(school.GateId, school.Id);
        var scan = new { cardCode = await CardOf(school), direction = "In" };

        var answers = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => gate.Post("/gate/scans", scan).Read<ScanResponse>()));

        Assert.Single(answers, answer => !answer.IsRepeat);
        await gate.Post("/gate/scans", scan with { direction = "Out" }).Is(HttpStatusCode.OK);
        var alerts = await api.LoginAs(school.ParentId, school.Id).Get<List<AlertResponse>>("/alerts");
        Assert.Equal([AlertType.Departure, AlertType.Arrival], alerts.Select(row => row.Type));
        Assert.Contains("Ada A arrived at school at", alerts[1].Body);
        Assert.Equal(2, (await gate.Get<List<ScanResponse>>("/gate/scans")).Count);
        Assert.Empty(await api.LoginAs(school.OtherTeacherId, school.Id).Get<List<ScanResponse>>("/gate/scans"));
    }

    [Fact]
    public async Task A_card_from_another_school_and_a_teacher_at_the_gate_are_refused()
    {
        var school = await TestSchool.Create(api, Stop);
        var other = await TestSchool.Create(api, Stop);
        var scan = new { cardCode = await CardOf(other), direction = "In" };

        await api.LoginAs(school.GateId, school.Id).Post("/gate/scans", scan).Is(HttpStatusCode.BadRequest);
        await api.LoginAs(school.TeacherId, school.Id).Post("/gate/scans", scan).Is(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Absence_alerts_wait_for_the_teacher_to_confirm()
    {
        var school = await TestSchool.Create(api, Stop);
        var teacher = api.LoginAs(school.TeacherId, school.Id);
        var parent = api.LoginAs(school.ParentId, school.Id);
        var url = $"/classes/{school.ClassId}/register";
        object Mark(string status) => new
        {
            date = Today, marks = new[] { new { studentId = school.PupilId, status, reason = "Sick" } }
        };
        await teacher.Post($"{url}/confirm", new { date = Today }).Is(HttpStatusCode.Conflict, "1 are not marked");

        await teacher.Put(url, Mark("Absent")).Is(HttpStatusCode.NoContent);
        Assert.Empty(await parent.Get<List<AlertResponse>>("/alerts"));
        Assert.Empty(await parent.Get<List<AttendanceDayResponse>>($"/students/{school.PupilId}/attendance"));

        var answers = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => teacher.Post($"{url}/confirm", new { date = Today })));
        Assert.Single(answers, answer => answer.StatusCode == HttpStatusCode.NoContent);
        Assert.Equal(AlertType.Absence, Assert.Single(await parent.Get<List<AlertResponse>>("/alerts")).Type);
        Assert.Single(await parent.Get<List<AttendanceDayResponse>>($"/students/{school.PupilId}/attendance"));

        // Saving the same mark again sends nothing. A correction back to absent does.
        await teacher.Put(url, Mark("Absent")).Is(HttpStatusCode.NoContent);
        Assert.Single(await parent.Get<List<AlertResponse>>("/alerts"));
        await teacher.Put(url, Mark("Present")).Is(HttpStatusCode.NoContent);
        await teacher.Put(url, Mark("Absent")).Is(HttpStatusCode.NoContent);
        Assert.Equal(2, (await parent.Get<List<AlertResponse>>("/alerts")).Count);
    }

    [Fact]
    public async Task The_register_refuses_future_days_and_pupils_of_another_class()
    {
        var school = await TestSchool.Create(api, Stop);
        var teacher = api.LoginAs(school.TeacherId, school.Id);
        object Body(DateOnly date, Guid studentId) => new { date, marks = new[] { new { studentId, status = "Present" } } };

        await teacher.Put($"/classes/{school.ClassId}/register", Body(Today.AddDays(1), school.PupilId))
            .Is(HttpStatusCode.BadRequest, "not come yet");
        await teacher.Put($"/classes/{school.ClassId}/register", Body(Today, school.OtherClassPupilId))
            .Is(HttpStatusCode.BadRequest, "not in this class");
    }

    [Fact]
    public void A_school_day_is_a_day_in_Lagos()
    {
        var (from, until) = SchoolPortal.Api.Shared.SchoolClock.DayInUtc(new DateOnly(2027, 1, 11));

        Assert.Equal(new DateTimeOffset(2027, 1, 10, 23, 0, 0, TimeSpan.Zero), from);
        Assert.Equal(TimeSpan.FromDays(1), until - from);
    }
}
