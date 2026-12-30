using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using SchoolPortal.Api.Shared;
using SchoolPortal.Api.Shared.Database;

namespace SchoolPortal.Tests;

public class NoticeTests(ApiFixture api)
{
    private static CancellationToken Stop => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_notice_reaches_the_right_parents_and_they_can_answer()
    {
        var school = await TestSchool.Create(api, Stop);
        var teacher = api.LoginAs(school.TeacherId, school.Id);
        var parent = api.LoginAs(school.ParentId, school.Id);
        await teacher.Post("/notices", new { title = "All", body = "x" }).Is(HttpStatusCode.Forbidden);
        await teacher.Post("/notices", new { title = "B", body = "x", classId = school.OtherClassId }).Is(HttpStatusCode.Forbidden);
        var trip = await teacher.Post("/notices",
            new { title = "Trip", body = "Friday", classId = school.ClassId, needsReply = true }).Read<NoticeResponse>();
        var other = await api.LoginAs(school.OfficeId, school.Id).Post("/notices",
            new { title = "Other class", body = "x", classId = school.OtherClassId, needsReply = true }).Read<NoticeResponse>();

        Assert.Equal("Trip", Assert.Single(await parent.Get<List<NoticeResponse>>("/notices")).Title);
        Assert.Equal("Trip", Assert.Single(await parent.Get<List<AlertResponse>>("/alerts")).Title);
        var reply = new { studentId = school.PupilId, answer = true };
        await parent.Put($"/notices/{trip.Id}/reply", reply).Is(HttpStatusCode.OK);
        await parent.Put($"/notices/{trip.Id}/reply", reply with { answer = false }).Is(HttpStatusCode.OK);
        await parent.Put($"/notices/{trip.Id}/reply", reply with { studentId = school.OtherClassPupilId }).Is(HttpStatusCode.Forbidden);
        await parent.Put($"/notices/{other.Id}/reply", reply).Is(HttpStatusCode.NotFound);
        Assert.False(Assert.Single(await teacher.Get<List<NoticeReplyResponse>>($"/notices/{trip.Id}/replies")).Answer);
        Assert.Equal(HttpStatusCode.Forbidden,
            await api.LoginAs(school.OtherTeacherId, school.Id).Status($"/notices/{trip.Id}/replies"));
    }

    [Fact]
    public async Task Alerts_are_tried_again_after_a_failure_and_give_up_after_five()
    {
        var school = await TestSchool.Create(api, Stop);
        var parent = api.LoginAs(school.ParentId, school.Id);
        var token = Guid.NewGuid().ToString();
        await parent.Post("/devices", new { pushToken = token, platform = "Android" }).Is(HttpStatusCode.OK);
        var office = api.LoginAs(school.OfficeId, school.Id);
        await office.Post("/notices", new { title = "Hello", body = "x" }).Is(HttpStatusCode.OK);
        var push = new BrokenPush(token) { IsBroken = true };

        var failed = await Send(school, push);
        Assert.Equal((AlertStatus.Queued, 1, "No signal"), (failed.Status, failed.Attempts, failed.LastError));
        Assert.True(failed.NextAttemptAt > DateTimeOffset.UtcNow);
        push.IsBroken = false;
        var sent = await Send(school, push);
        Assert.Equal((AlertStatus.Sent, 2, 1), (sent.Status, sent.Attempts, push.Sent));
        await Send(school, push);
        Assert.Equal(1, push.Sent);

        push.IsBroken = true;
        await office.Post("/notices", new { title = "Again", body = "x" }).Is(HttpStatusCode.OK);
        for (var i = 0; i < 5; i++)
            await Send(school, push);
        await using var db = api.OpenDatabase(school.Id);
        var again = await db.Alerts.SingleAsync(row => row.Title == "Again", Stop);
        Assert.Equal((AlertStatus.Failed, 5), (again.Status, again.Attempts));
    }

    [Fact]
    public async Task A_phone_that_changes_hands_stops_getting_the_first_persons_alerts()
    {
        var first = await TestSchool.Create(api, Stop);
        var second = await TestSchool.Create(api, Stop);
        var body = new { pushToken = Guid.NewGuid().ToString(), platform = "Iphone" };
        var device = await api.LoginAs(first.ParentId, first.Id).Post("/devices", body).Read<DeviceResponse>();
        await api.LoginAs(second.ParentId, second.Id).Post("/devices", body).Is(HttpStatusCode.OK);

        await api.LoginAs(first.ParentId, first.Id).Delete($"/devices/{device.Id}").Is(HttpStatusCode.NotFound);
        await api.LoginAs(second.ParentId, second.Id).Delete($"/devices/{device.Id}").Is(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_phone_without_the_app_is_forgotten()
    {
        var school = await TestSchool.Create(api, Stop);
        var token = Guid.NewGuid().ToString();
        await api.LoginAs(school.ParentId, school.Id).Post("/devices", new { pushToken = token, platform = "Android" }).Is(HttpStatusCode.OK);
        await api.LoginAs(school.OfficeId, school.Id).Post("/notices", new { title = "Hello", body = "x" }).Is(HttpStatusCode.OK);

        await Send(school, new BrokenPush(token) { IsGone = true });

        await using var db = api.OpenDatabase(school.Id);
        Assert.False(await db.Devices.AnyAsync(row => row.PushToken == token, Stop));
        Assert.Equal(AlertStatus.Failed, (await Send(school, new BrokenPush(token))).Status);
    }

    [Theory]
    [InlineData(200, """{"data":[{"status":"ok","id":"1"}]}""", null)]
    [InlineData(200, """{"data":[{"status":"error","message":"x","details":{"error":"DeviceNotRegistered"}}]}""", typeof(PhoneGoneException))]
    [InlineData(200, """{"data":[{"status":"error","message":"Too big"}]}""", typeof(HttpRequestException))]
    [InlineData(429, "{}", typeof(HttpRequestException))]
    public async Task Expo_answers_are_understood(int code, string answer, Type? error)
    {
        var expo = new FakeExpo((HttpStatusCode)code, answer);
        var settings = new ConfigurationBuilder().AddInMemoryCollection([new("Push:ExpoAccessToken", "secret")]).Build();
        var problem = await Record.ExceptionAsync(() =>
            new ExpoPushSender(new HttpClient(expo), settings).Send("ExponentPushToken[a]", "Arrived", "Ada arrived", Stop));

        Assert.Equal(error, problem?.GetType());
        Assert.Equal("Bearer secret", expo.Login);
        Assert.Contains("\"to\":\"ExponentPushToken[a]\"", expo.Body);
        Assert.Contains("\"title\":\"Arrived\",\"body\":\"Ada arrived\"", expo.Body);
    }

    private sealed class FakeExpo(HttpStatusCode code, string answer) : HttpMessageHandler
    {
        public string? Body { get; private set; }
        public string? Login { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken stop)
        {
            Login = request.Headers.Authorization?.ToString();
            Body = await request.Content!.ReadAsStringAsync(stop);
            return new HttpResponseMessage(code) { Content = new StringContent(answer) };
        }
    }

    /// <summary>Makes this school's waiting alerts due now, runs the sender, and returns the newest alert.</summary>
    private async Task<Alert> Send(TestSchool school, IPushSender push)
    {
        await using var db = api.OpenDatabase(school.Id);
        await db.Alerts.ExecuteUpdateAsync(set => set.SetProperty(row => row.NextAttemptAt, DateTimeOffset.UtcNow.AddMinutes(-1)), Stop);
        await using var scope = api.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        await new AlertDispatcher(services.GetRequiredService<AppDbContext>(), services.GetRequiredService<SchoolDatabase>(),
            push, services.GetRequiredService<SchoolClock>(), NullLogger<AlertDispatcher>.Instance).SendWaiting(Stop);
        return await db.Alerts.AsNoTracking().OrderByDescending(row => row.CreatedAt).FirstAsync(Stop);
    }

    /// <summary>Other tests run at the same time, so it only counts and breaks for one phone.</summary>
    private sealed class BrokenPush(string token) : IPushSender
    {
        public bool IsBroken { get; set; }
        public bool IsGone { get; init; }
        public int Sent { get; private set; }

        public Task Send(string pushToken, string title, string body, CancellationToken stop)
        {
            if (pushToken != token)
                return Task.CompletedTask;
            if (IsGone)
                throw new PhoneGoneException();
            if (IsBroken)
                throw new HttpRequestException("No signal");
            Sent++;
            return Task.CompletedTask;
        }
    }
}
