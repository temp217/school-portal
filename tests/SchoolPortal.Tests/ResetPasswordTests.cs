namespace SchoolPortal.Tests;

public class ResetPasswordTests(ApiFixture api)
{
    private const string OwnPassword = "my own password";
    private static CancellationToken Stop => TestContext.Current.CancellationToken;

    private Task<HttpResponseMessage> Login(string phone, string password) =>
        api.CreateClient().Post("/auth/login", new { phone, password });

    private HttpClient With(SessionResponse session)
    {
        var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", session.AccessToken);
        return client;
    }

    private async Task<string> PhoneOf(Guid userId)
    {
        await using var db = api.OpenDatabase(null);
        return await db.Users.Where(row => row.Id == userId).Select(row => row.Phone).SingleAsync(Stop);
    }

    private static string ForParent(TestSchool school) =>
        $"/students/{school.PupilId}/parents/{school.ParentId}/reset-password";

    private async Task<string> ForStaff(TestSchool school, Guid userId)
    {
        await using var db = api.OpenDatabase(school.Id);
        return $"/staff/{await db.SchoolMembers.Where(row => row.UserId == userId).Select(row => row.Id).SingleAsync(Stop)}/reset-password";
    }

    [Theory]
    [InlineData("Hope School", "HopeSchool05032027"), InlineData("st. mary's COLLEGE", "StMarysCollege05032027"), InlineData("--", "School05032027")]
    public void The_password_is_the_school_name_and_the_date(string school, string password) =>
        Assert.Equal(password, ResetPasswordService.PasswordFor(school, new DateOnly(2027, 3, 5)));

    [Fact]
    public async Task A_parent_must_change_the_password_from_the_teacher_before_anything_else()
    {
        var school = await TestSchool.Create(api, Stop);
        var phone = await PhoneOf(school.ParentId);
        var teacher = api.LoginAs(school.TeacherId, school.Id);

        // The parent has an older login, on a phone that may be lost.
        await using (var db = api.OpenDatabase(null))
            await db.Users.Where(row => row.Id == school.ParentId).ExecuteUpdateAsync(
                set => set.SetProperty(row => row.PasswordHash, Passwords.Hash("forgotten one")), Stop);
        var old = await Login(phone, "forgotten one").Read<SessionResponse>();
        Assert.False(old.MustChangePassword);

        var given = await teacher.Post(ForParent(school)).Read<TemporaryPasswordResponse>();
        Assert.Matches("^School[0-9]{8}$", given.Password);
        await Login(phone, "forgotten one").Is(HttpStatusCode.Unauthorized);
        await api.CreateClient().Post("/auth/refresh", new { refreshToken = old.RefreshToken }).Is(HttpStatusCode.Unauthorized);

        var first = await Login(phone, given.Password).Read<SessionResponse>();
        Assert.Equal((true, null), (first.MustChangePassword, first.CurrentSchoolId));
        Assert.Equal(HttpStatusCode.Forbidden, await With(first).Status("/my-children"));
        // Neither picking the school nor renewing the login is a way around it.
        var chosen = await With(first).Post("/auth/choose-school", new { schoolId = school.Id }).Read<SessionResponse>();
        Assert.Equal(HttpStatusCode.Forbidden, await With(chosen).Status("/my-children"));
        var renewed = await api.CreateClient().Post("/auth/refresh", new { refreshToken = chosen.RefreshToken }).Read<SessionResponse>();
        Assert.Equal(HttpStatusCode.Forbidden, await With(renewed).Status("/my-children"));

        object Change(string newPassword) => new { currentPassword = given.Password, newPassword };
        await With(renewed).Post("/auth/change-password", Change(given.Password)).Is(HttpStatusCode.BadRequest, "different");
        var own = await With(renewed).Post("/auth/change-password", Change(OwnPassword)).Read<SessionResponse>();
        Assert.Equal((false, school.Id), (own.MustChangePassword, own.CurrentSchoolId!.Value));
        Assert.Single(await With(own).Get<List<StudentResponse>>("/my-children"));
        await Login(phone, given.Password).Is(HttpStatusCode.Unauthorized);
        Assert.False((await Login(phone, OwnPassword).Read<SessionResponse>()).MustChangePassword);

        await using var log = api.OpenDatabase(school.Id);
        var row = await log.AuditLogs.SingleAsync(entry => entry.Action == "PasswordReset", Stop);
        Assert.Equal((school.TeacherId, "Parent"), (row.UserId!.Value, row.Details));
    }

    [Fact]
    public async Task A_temporary_password_ends()
    {
        var school = await TestSchool.Create(api, Stop);
        var phone = await PhoneOf(school.ParentId);
        var given = await api.LoginAs(school.TeacherId, school.Id).Post(ForParent(school)).Read<TemporaryPasswordResponse>();
        var session = await Login(phone, given.Password).Read<SessionResponse>();
        await using (var db = api.OpenDatabase(null))
            await db.Users.Where(row => row.Id == school.ParentId).ExecuteUpdateAsync(
                set => set.SetProperty(row => row.TemporaryPasswordUntil, DateTimeOffset.UtcNow.AddMinutes(-1)), Stop);

        await Login(phone, given.Password).Is(HttpStatusCode.Unauthorized, "has ended");
        await With(session).Post("/auth/change-password", new { currentPassword = given.Password, newPassword = OwnPassword })
            .Is(HttpStatusCode.Unauthorized, "has ended");
        // Saying it only after the right password keeps it from telling strangers who was reset.
        var wrong = await Login(phone, "wrong password");
        await wrong.Is(HttpStatusCode.Unauthorized, "is wrong");
    }

    [Fact]
    public async Task Each_person_is_reset_only_by_the_right_one()
    {
        var school = await TestSchool.Create(api, Stop);
        var teacherUrl = await ForStaff(school, school.TeacherId);
        var headUrl = await ForStaff(school, school.HeadId);
        foreach (var person in new[] { school.HeadId, school.OfficeId, school.TeacherId, school.ParentId })
            await api.LoginAs(person, school.Id).Post(teacherUrl).Is(HttpStatusCode.Forbidden);
        foreach (var person in new[] { school.ProprietorId, school.HeadId, school.OtherTeacherId, school.SubjectTeacherId, school.ParentId })
            await api.LoginAs(person, school.Id).Post(ForParent(school)).Is(HttpStatusCode.Forbidden);

        var owner = api.LoginAs(school.ProprietorId, school.Id);
        await owner.Post(teacherUrl).Is(HttpStatusCode.OK);
        await owner.Post(headUrl).Is(HttpStatusCode.OK);
        await owner.Post(await ForStaff(school, school.ParentId)).Is(HttpStatusCode.NotFound);
        await owner.Post(await ForStaff(school, school.ProprietorId)).Is(HttpStatusCode.Conflict, "run School Portal");
        await api.LoginAs(school.TeacherId, school.Id)
            .Post($"/students/{school.PupilId}/parents/{school.OtherTeacherId}/reset-password").Is(HttpStatusCode.NotFound);

        var other = await TestSchool.Create(api, Stop);
        await api.LoginAs(other.ProprietorId, other.Id).Post(teacherUrl).Is(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task A_reset_cannot_open_another_school_or_a_colleagues_login()
    {
        var school = await TestSchool.Create(api, Stop);
        var other = await TestSchool.Create(api, Stop);
        var teacher = api.LoginAs(school.TeacherId, school.Id);
        async Task Join(Guid schoolId, SchoolRole role)
        {
            await using var db = api.OpenDatabase(schoolId);
            db.SchoolMembers.Add(new SchoolMember { UserId = school.ParentId, Role = role, Status = MemberStatus.Active });
            await db.SaveChangesAsync(Stop);
        }

        await Join(school.Id, SchoolRole.Office);
        await teacher.Post(ForParent(school)).Is(HttpStatusCode.Conflict, "also works in the school");
        await Join(other.Id, SchoolRole.Parent);
        await teacher.Post(ForParent(school)).Is(HttpStatusCode.Conflict, "another school");
        await using var check = api.OpenDatabase(null);
        Assert.Null((await check.Users.SingleAsync(row => row.Id == school.ParentId, Stop)).TemporaryPasswordUntil);
    }

    [Fact]
    public async Task The_platform_owner_resets_a_proprietor_with_a_command()
    {
        var school = await TestSchool.Create(api, Stop);
        var phone = await PhoneOf(school.ProprietorId);
        await using (var db = api.OpenDatabase(null))
            await db.Users.Where(row => row.Id == school.ProprietorId).ExecuteUpdateAsync(
                set => set.SetProperty(row => row.PasswordHash, Passwords.Hash("forgotten one")), Stop);
        async Task<(int Code, string Text)> Run(string? number)
        {
            var output = new StringWriter();
            var options = new Microsoft.Extensions.Configuration.ConfigurationManager { ["phone"] = number };
            return (await ResetPasswordCommand.Run(api.Services, options, output), output.ToString());
        }

        Assert.Equal(1, (await Run("0801")).Code);
        Assert.Equal(1, (await Run(TestSchool.NewPhone())).Code);
        var (code, text) = await Run(phone);
        Assert.Equal(0, code);
        Assert.Contains("Owner, Proprietor at School", text);
        var password = System.Text.RegularExpressions.Regex.Match(text, "password: (\\S+)").Groups[1].Value;
        Assert.True((await Login(phone, password).Read<SessionResponse>()).MustChangePassword);
        await using var log = api.OpenDatabase(school.Id);
        Assert.Null((await log.AuditLogs.SingleAsync(row => row.Action == "PasswordReset", Stop)).UserId);
    }
}
