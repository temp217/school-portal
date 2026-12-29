using Microsoft.AspNetCore.Hosting;

namespace SchoolPortal.Tests;

public class LoginTests(ApiFixture api)
{
    private const string Password = "a good password";
    private static CancellationToken Stop => TestContext.Current.CancellationToken;

    private HttpClient WithToken(SessionResponse session)
    {
        var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", session.AccessToken);
        return client;
    }

    private Task<HttpResponseMessage> Login(string phone, string password = Password) =>
        api.CreateClient().Post("/auth/login", new { phone, password });

    private Task<HttpResponseMessage> Accept(string code, string phone, string password = Password) =>
        api.CreateClient().Post("/auth/accept-invite", new { code, phone, password });

    private async Task<string> InviteStaff(TestSchool school, string phone, string role) =>
        (await api.LoginAs(school.ProprietorId, school.Id).Post("/invites/staff",
            new { fullName = "New Person", phone, role }).Read<InviteCodeResponse>()).Code;

    [Fact]
    public async Task The_platform_owner_creates_a_school_and_the_proprietor_accepts()
    {
        var phone = TestSchool.NewPhone();
        var output = new StringWriter();
        var options = new Microsoft.Extensions.Configuration.ConfigurationManager
        {
            ["name"] = "Hope School", ["owner"] = "Ada Obi", ["phone"] = phone
        };

        Assert.Equal(0, await CreateSchoolCommand.Run(api.Services, options, output));
        var code = System.Text.RegularExpressions.Regex.Match(output.ToString(), "invite code: (\\w{8})").Groups[1].Value;
        var session = await Accept(code, phone).Read<SessionResponse>();

        Assert.Equal("Hope School", (await WithToken(session).Get<SchoolResponse>("/school")).Name);
        Assert.Equal([SchoolRole.Proprietor], Assert.Single(session.Schools).Roles);
        options["phone"] = "0801";
        Assert.Equal(1, await CreateSchoolCommand.Run(api.Services, options, output));
    }

    [Fact]
    public async Task Staff_are_invited_accept_and_log_in()
    {
        var school = await TestSchool.Create(api, Stop);
        var phone = TestSchool.NewPhone();
        await Accept(await InviteStaff(school, phone, "Teacher"), phone).Read<SessionResponse>();

        var session = await Login(phone).Read<SessionResponse>();

        Assert.Equal(school.Id, session.CurrentSchoolId);
        Assert.Equal(phone, (await WithToken(session).Get<MeResponse>("/auth/me")).Phone);
        await Login(phone, "wrong password").Is(HttpStatusCode.Unauthorized);
        await Login(TestSchool.NewPhone()).Is(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Only_the_proprietor_invites_staff_and_not_another_proprietor()
    {
        var school = await TestSchool.Create(api, Stop);
        var body = new { fullName = "X", phone = TestSchool.NewPhone(), role = "Teacher" };

        foreach (var person in new[] { school.HeadId, school.TeacherId, school.OfficeId, school.ParentId })
            await api.LoginAs(person, school.Id).Post("/invites/staff", body).Is(HttpStatusCode.Forbidden);
        await api.LoginAs(school.ProprietorId, school.Id).Post("/invites/staff", body with { role = "Proprietor" })
            .Is(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task An_invite_works_once_even_when_used_at_the_same_time()
    {
        var school = await TestSchool.Create(api, Stop);
        var phone = TestSchool.NewPhone();
        var code = await InviteStaff(school, phone, "Office");

        var answers = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Accept(code, phone)));

        Assert.Single(answers, answer => answer.StatusCode == HttpStatusCode.OK);
        Assert.Equal(4, answers.Count(answer => answer.StatusCode == HttpStatusCode.BadRequest));
    }

    [Fact]
    public async Task Expired_cancelled_and_wrong_phone_invites_do_not_work()
    {
        var school = await TestSchool.Create(api, Stop);
        string first = TestSchool.NewPhone(), second = TestSchool.NewPhone();
        var expired = await InviteStaff(school, first, "Office");
        await using (var db = api.OpenDatabase(school.Id))
            await db.Invites.ExecuteUpdateAsync(set => set.SetProperty(row => row.ExpiresAt, DateTimeOffset.UtcNow), Stop);
        var cancelled = await InviteStaff(school, second, "Office");
        await Accept(cancelled, first).Is(HttpStatusCode.BadRequest);
        var owner = api.LoginAs(school.ProprietorId, school.Id);
        var waiting = (await owner.Get<List<InviteResponse>>("/invites")).Single(row => row.State == InviteState.Waiting);
        await owner.Delete($"/invites/{waiting.Id}").Is(HttpStatusCode.NoContent);

        await Accept(expired, first).Is(HttpStatusCode.BadRequest);
        await Accept(cancelled, second).Is(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task An_invite_cannot_take_over_a_login_that_exists()
    {
        var school = await TestSchool.Create(api, Stop);
        var other = await TestSchool.Create(api, Stop);
        var phone = TestSchool.NewPhone();
        await Accept(await InviteStaff(school, phone, "Office"), phone).Is(HttpStatusCode.OK);
        var code = await InviteStaff(other, phone, "Office");

        await Accept(code, phone, "attacker password").Is(HttpStatusCode.Unauthorized);
        await Login(phone, "attacker password").Is(HttpStatusCode.Unauthorized);
        // The failed try did not use the invite up.
        await Accept(code, phone).Is(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_person_in_two_schools_picks_one()
    {
        var first = await TestSchool.Create(api, Stop);
        var second = await TestSchool.Create(api, Stop);
        var stranger = await TestSchool.Create(api, Stop);
        var phone = TestSchool.NewPhone();
        await Accept(await InviteStaff(first, phone, "Office"), phone).Is(HttpStatusCode.OK);
        await Accept(await InviteStaff(second, phone, "Gate"), phone).Is(HttpStatusCode.OK);

        var session = await Login(phone).Read<SessionResponse>();

        Assert.Null(session.CurrentSchoolId);
        Assert.Equal(2, session.Schools.Count);
        var client = WithToken(session);
        Assert.Equal(HttpStatusCode.Forbidden, await client.Status("/school"));
        await client.Post("/auth/choose-school", new { schoolId = stranger.Id }).Is(HttpStatusCode.Forbidden);
        var picked = await client.Post("/auth/choose-school", new { schoolId = second.Id }).Read<SessionResponse>();
        Assert.Equal(second.Id, (await WithToken(picked).Get<SchoolResponse>("/school")).Id);
        // The choice stays after a refresh, and the login from before the choice has ended.
        Assert.Equal(second.Id, (await Refresh(picked).Read<SessionResponse>()).CurrentSchoolId);
        await Refresh(session).Is(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_teacher_works_in_one_school_only()
    {
        var first = await TestSchool.Create(api, Stop);
        var second = await TestSchool.Create(api, Stop);
        var phone = TestSchool.NewPhone();
        var session = await Accept(await InviteStaff(first, phone, "Teacher"), phone).Read<SessionResponse>();
        var code = await InviteStaff(second, phone, "Teacher");

        await Accept(code, phone).Is(HttpStatusCode.Conflict, "already a teacher in another school");

        var owner = api.LoginAs(first.ProprietorId, first.Id);
        var member = (await owner.Get<List<StaffResponse>>("/staff")).Single(row => row.Phone == phone);
        await owner.Delete($"/staff/{member.MemberId}").Is(HttpStatusCode.NoContent);
        Assert.Equal(HttpStatusCode.Forbidden, await WithToken(session).Status("/school"));
        await Accept(code, phone).Is(HttpStatusCode.OK);
    }

    private Task<HttpResponseMessage> Refresh(SessionResponse session) =>
        api.CreateClient().Post("/auth/refresh", new { refreshToken = session.RefreshToken });

    [Fact]
    public async Task Using_an_old_refresh_token_ends_the_login()
    {
        var school = await TestSchool.Create(api, Stop);
        var phone = TestSchool.NewPhone();
        var first = await Accept(await InviteStaff(school, phone, "Office"), phone).Read<SessionResponse>();
        var second = await Refresh(first).Read<SessionResponse>();

        await Refresh(first).Is(HttpStatusCode.Unauthorized);

        await Refresh(second).Is(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Logout_and_password_change_end_logins()
    {
        var school = await TestSchool.Create(api, Stop);
        var phone = TestSchool.NewPhone();
        var first = await Accept(await InviteStaff(school, phone, "Office"), phone).Read<SessionResponse>();
        await WithToken(first).Post("/auth/logout").Is(HttpStatusCode.NoContent);
        await Refresh(first).Is(HttpStatusCode.Unauthorized);

        var second = await Login(phone).Read<SessionResponse>();
        var change = new { currentPassword = "wrong password", newPassword = "another password" };
        await WithToken(second).Post("/auth/change-password", change).Is(HttpStatusCode.BadRequest);
        await WithToken(second).Post("/auth/change-password", change with { currentPassword = Password })
            .Is(HttpStatusCode.OK);
        await Refresh(second).Is(HttpStatusCode.Unauthorized);
        await Login(phone).Is(HttpStatusCode.Unauthorized);
        await Login(phone, "another password").Is(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Too_many_tries_on_one_phone_are_blocked()
    {
        var phone = TestSchool.NewPhone();
        for (var i = 0; i < 10; i++)
            await Login(phone, "guess").Is(HttpStatusCode.Unauthorized);

        await Login(phone, "guess").Is(HttpStatusCode.TooManyRequests);
        await Accept("AAAAAAAA", phone).Is(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task Too_many_tries_from_one_address_are_blocked()
    {
        await using var strict = api.WithWebHostBuilder(
            host => host.UseSetting("RateLimits:RequestsPerMinutePerAddress", "3"));
        var client = strict.CreateClient();
        for (var i = 0; i < 3; i++)
            await client.Post("/auth/login", new { phone = TestSchool.NewPhone(), password = "guess" })
                .Is(HttpStatusCode.Unauthorized);

        await client.Post("/auth/login", new { phone = TestSchool.NewPhone(), password = "guess" })
            .Is(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task Bad_values_get_a_clear_message()
    {
        var school = await TestSchool.Create(api, Stop);

        await api.LoginAs(school.ProprietorId, school.Id).Post("/invites/staff",
            new { fullName = "X", phone = TestSchool.NewPhone(), role = "King" }).Is(HttpStatusCode.BadRequest, "$.role");
        await Login("08012345678").Is(HttpStatusCode.BadRequest, "international format");
    }
}
