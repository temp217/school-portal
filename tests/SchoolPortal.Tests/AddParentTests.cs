using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using SchoolPortal.Api.Modules.Identity;
using SchoolPortal.Api.Modules.Students;

namespace SchoolPortal.Tests;

public class AddParentTests(ApiFixture api)
{
    private static CancellationToken Stop => TestContext.Current.CancellationToken;

    private static Task<HttpResponseMessage> Add(
        HttpClient client, Guid pupilId, string? phone = null, string relationship = "Mother") =>
        client.PostAsJsonAsync("/parents", new
        {
            studentId = pupilId, fullName = "Ada Obi", phone = phone ?? TestSchool.NewPhone(), relationship
        }, Stop);

    private static async Task AssertRejected(HttpResponseMessage response, string message)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(message, await response.Content.ReadAsStringAsync(Stop));
    }

    [Fact]
    public async Task Needs_a_login()
    {
        var school = await TestSchool.Create(api, Stop);

        var response = await Add(api.CreateClient(), school.PupilId);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task A_parent_cannot_add_parents()
    {
        var school = await TestSchool.Create(api, Stop);

        var response = await Add(api.LoginAs(school.ParentId, school.Id), school.PupilId);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task A_removed_teacher_is_blocked_even_with_a_valid_token()
    {
        var school = await TestSchool.Create(api, Stop);
        await using (var db = api.OpenDatabase(school.Id))
            await db.SchoolMembers.Where(row => row.UserId == school.TeacherId)
                .ExecuteUpdateAsync(set => set.SetProperty(row => row.Status, MemberStatus.Removed), Stop);

        var response = await Add(api.LoginAs(school.TeacherId, school.Id), school.PupilId);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task A_teacher_cannot_change_another_class()
    {
        var school = await TestSchool.Create(api, Stop);

        var response = await Add(api.LoginAs(school.TeacherId, school.Id), school.OtherClassPupilId);

        await AssertRejected(response, "not in your class");
    }

    [Fact]
    public async Task A_subject_teacher_is_not_the_class_teacher()
    {
        var school = await TestSchool.Create(api, Stop);

        var response = await Add(api.LoginAs(school.SubjectTeacherId, school.Id), school.PupilId);

        await AssertRejected(response, "not in your class");
    }

    [Fact]
    public async Task A_teacher_cannot_reach_a_pupil_in_another_school()
    {
        var mine = await TestSchool.Create(api, Stop);
        var theirs = await TestSchool.Create(api, Stop);

        await AssertRejected(
            await Add(api.LoginAs(mine.TeacherId, mine.Id), theirs.PupilId), "Not found in this school");
        // A token for a school where they are not a teacher gives nothing either.
        Assert.Equal(HttpStatusCode.Forbidden,
            (await Add(api.LoginAs(mine.TeacherId, theirs.Id), theirs.PupilId)).StatusCode);
    }

    [Fact]
    public async Task Bad_phone_and_relationship_are_rejected()
    {
        var school = await TestSchool.Create(api, Stop);
        var teacher = api.LoginAs(school.TeacherId, school.Id);

        await AssertRejected(await Add(teacher, school.PupilId, "08012345678"), "international format");
        await AssertRejected(await Add(teacher, school.PupilId, relationship: "99"), "Relationship");
    }

    [Fact]
    public async Task A_new_parent_gets_a_login_a_link_and_an_audit_row()
    {
        var school = await TestSchool.Create(api, Stop);
        var phone = TestSchool.NewPhone();

        var response = await Add(api.LoginAs(school.TeacherId, school.Id), school.PupilId, phone);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var parent = await response.Content.ReadFromJsonAsync<AddParentResponse>(Stop);
        Assert.True(parent!.IsNewLogin);
        await using var db = api.OpenDatabase(school.Id);
        var link = await db.StudentParents.Include(row => row.Parent).SingleAsync(Stop);
        Assert.Equal((school.PupilId, parent.ParentId, phone), (link.StudentId, link.ParentId, link.Parent.Phone));
        Assert.Equal(MemberStatus.Invited,
            (await db.SchoolMembers.SingleAsync(row => row.UserId == parent.ParentId, Stop)).Status);
        var audit = await db.AuditLogs.SingleAsync(Stop);
        Assert.Equal((school.TeacherId, $"StudentParents/{link.Id}"), (audit.UserId!.Value, audit.Record));
    }

    [Fact]
    public async Task The_same_phone_links_the_same_person_in_two_schools_but_only_once_per_child()
    {
        var first = await TestSchool.Create(api, Stop);
        var second = await TestSchool.Create(api, Stop);
        var phone = TestSchool.NewPhone();

        var one = await Add(api.LoginAs(first.TeacherId, first.Id), first.PupilId, phone);
        var two = await Add(api.LoginAs(second.TeacherId, second.Id), second.PupilId, phone);
        var again = await Add(api.LoginAs(first.TeacherId, first.Id), first.PupilId, phone);

        var created = await one.Content.ReadFromJsonAsync<AddParentResponse>(Stop);
        var linked = await two.Content.ReadFromJsonAsync<AddParentResponse>(Stop);
        Assert.Equal(created! with { IsNewLogin = false }, linked);
        await AssertRejected(again, "already a parent of this child");
    }

    [Fact]
    public async Task Losing_a_race_gives_a_409_and_saves_nothing()
    {
        var school = await TestSchool.Create(api, Stop);
        var phone = TestSchool.NewPhone();

        // Another request has added this phone number but not committed, so our checks cannot see it.
        await using var rival = api.OpenDatabase(null);
        await using var transaction = await rival.Database.BeginTransactionAsync(Stop);
        rival.Users.Add(new User { FullName = "Rival", Phone = phone });
        await rival.SaveChangesAsync(Stop);

        var request = Add(api.LoginAs(school.TeacherId, school.Id), school.PupilId, phone);
        while (!request.IsCompleted && await rival.Database.SqlQuery<int>(
            $"""SELECT count(*)::int AS "Value" FROM pg_stat_activity WHERE wait_event_type = 'Lock'""")
            .SingleAsync(Stop) == 0)
            await Task.Delay(20, Stop);
        await transaction.CommitAsync(Stop);

        Assert.Equal(HttpStatusCode.Conflict, (await request).StatusCode);
        await using var db = api.OpenDatabase(school.Id);
        Assert.False(await db.StudentParents.AnyAsync(Stop));
    }
}
