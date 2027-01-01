namespace SchoolPortal.Tests;

public class AddParentTests(ApiFixture api)
{
    private const string Password = "a good password";
    private static CancellationToken Stop => TestContext.Current.CancellationToken;

    private static Task<HttpResponseMessage> Add(
        HttpClient client, Guid pupilId, string? phone = null, string relationship = "Mother") =>
        client.Post("/parents", new
        {
            studentId = pupilId, fullName = "Ngozi Obi", phone = phone ?? TestSchool.NewPhone(), relationship
        });

    private Task<HttpResponseMessage> Accept(string code, string phone) =>
        api.CreateClient().Post("/auth/accept-invite", new { code, phone, password = Password });

    [Fact]
    public async Task Only_teachers_can_add_parents()
    {
        var school = await TestSchool.Create(api, Stop);

        foreach (var person in new[] { school.ParentId, school.OfficeId, school.HeadId, school.ProprietorId, school.GateId })
            await Add(api.LoginAs(person, school.Id), school.PupilId).Is(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task A_parent_agrees_once_and_sees_it_but_nobody_else_can_agree()
    {
        var school = await TestSchool.Create(api, Stop);
        var theirs = await TestSchool.Create(api, Stop);
        var parent = api.LoginAs(school.ParentId, school.Id);
        var url = $"/students/{school.PupilId}/consent";

        Assert.Null((await parent.Get<ConsentResponse>(url)).ConsentAt);
        await parent.Post(url).Is(HttpStatusCode.OK);
        var agreed = (await parent.Get<ConsentResponse>(url)).ConsentAt;
        Assert.NotNull(agreed);
        // Pressing again keeps the first time.
        await parent.Post(url).Is(HttpStatusCode.OK);
        Assert.Equal(agreed, (await parent.Get<ConsentResponse>(url)).ConsentAt);
        Assert.Equal(agreed, Assert.Single(await api.LoginAs(school.TeacherId, school.Id)
            .Get<List<ParentResponse>>($"/students/{school.PupilId}/parents")).ConsentAt);

        foreach (var client in new[] { api.LoginAs(school.TeacherId, school.Id), api.LoginAs(school.HeadId, school.Id),
            api.LoginAs(theirs.ParentId, theirs.Id) })
        {
            Assert.Equal(HttpStatusCode.Forbidden, await client.Status(url));
            await client.Post(url).Is(HttpStatusCode.Forbidden);
        }
        Assert.Equal(HttpStatusCode.Forbidden, await parent.Status($"/students/{school.OtherClassPupilId}/consent"));
    }

    [Fact]
    public async Task A_removed_teacher_is_blocked_even_with_a_valid_token()
    {
        var school = await TestSchool.Create(api, Stop);
        await using (var db = api.OpenDatabase(school.Id))
            await db.SchoolMembers.Where(row => row.UserId == school.TeacherId)
                .ExecuteUpdateAsync(set => set.SetProperty(row => row.Status, MemberStatus.Removed), Stop);

        await Add(api.LoginAs(school.TeacherId, school.Id), school.PupilId).Is(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task A_teacher_can_only_add_parents_to_their_own_class()
    {
        var school = await TestSchool.Create(api, Stop);
        var other = await TestSchool.Create(api, Stop);
        var teacher = api.LoginAs(school.TeacherId, school.Id);

        await Add(teacher, school.OtherClassPupilId).Is(HttpStatusCode.BadRequest, "not in your class");
        await Add(teacher, other.PupilId).Is(HttpStatusCode.BadRequest, "Not found in this school");
        await Add(api.LoginAs(school.SubjectTeacherId, school.Id), school.PupilId)
            .Is(HttpStatusCode.BadRequest, "not in your class");
    }

    [Fact]
    public async Task A_parent_is_linked_only_after_accepting()
    {
        var school = await TestSchool.Create(api, Stop);
        var phone = TestSchool.NewPhone();
        var invite = await Add(api.LoginAs(school.TeacherId, school.Id), school.PupilId, phone)
            .Read<InviteCodeResponse>();
        await using var db = api.OpenDatabase(school.Id);
        Assert.False(await db.StudentParents.AnyAsync(row => row.Parent.Phone == phone, Stop));
        Assert.False(await db.Users.AnyAsync(row => row.Phone == phone, Stop));

        var session = await Accept(invite.Code, phone).Read<SessionResponse>();

        var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", session.AccessToken);
        var child = Assert.Single(await client.Get<List<StudentResponse>>("/my-children"));
        Assert.Equal(school.PupilId, child.Id);
        Assert.Null(child.CardCode);
        Assert.Equal(["ParentInvited", "ParentLinked"],
            await db.AuditLogs.OrderBy(row => row.CreatedAt).Select(row => row.Action).ToListAsync(Stop));
    }

    [Fact]
    public async Task One_parent_can_have_children_in_two_classes()
    {
        var school = await TestSchool.Create(api, Stop);
        var phone = TestSchool.NewPhone();
        var first = await Add(api.LoginAs(school.TeacherId, school.Id), school.PupilId, phone).Read<InviteCodeResponse>();
        await Accept(first.Code, phone).Is(HttpStatusCode.OK);

        // The teacher of the other child invites the same phone number. It stays one login, now with two children.
        var second = await Add(api.LoginAs(school.OtherTeacherId, school.Id), school.OtherClassPupilId, phone)
            .Read<InviteCodeResponse>();
        var session = await Accept(second.Code, phone).Read<SessionResponse>();

        var parent = api.CreateClient();
        parent.DefaultRequestHeaders.Authorization = new("Bearer", session.AccessToken);
        var children = await parent.Get<List<StudentResponse>>("/my-children");
        Assert.Equal([(school.PupilId, "Primary 5 A"), (school.OtherClassPupilId, "Primary 5 B")],
            children.OrderBy(row => row.ClassName).Select(row => (row.Id, row.ClassName!)));
        // Each teacher still sees only their own class.
        Assert.Equal(HttpStatusCode.Forbidden,
            await api.LoginAs(school.TeacherId, school.Id).Status($"/students/{school.OtherClassPupilId}"));
    }

    [Fact]
    public async Task The_same_parent_cannot_be_invited_twice_to_one_child()
    {
        var school = await TestSchool.Create(api, Stop);
        var teacher = api.LoginAs(school.TeacherId, school.Id);
        var phone = TestSchool.NewPhone();
        var invite = await Add(teacher, school.PupilId, phone).Read<InviteCodeResponse>();

        await Add(teacher, school.PupilId, phone).Is(HttpStatusCode.BadRequest, "already has an invite");
        await Accept(invite.Code, phone).Is(HttpStatusCode.OK);
        await Add(teacher, school.PupilId, phone).Is(HttpStatusCode.BadRequest, "already a parent of this child");
    }

    [Fact]
    public async Task An_invite_can_be_edited_once_and_the_old_code_stops_working()
    {
        var school = await TestSchool.Create(api, Stop);
        var teacher = api.LoginAs(school.TeacherId, school.Id);
        string wrong = TestSchool.NewPhone(), right = TestSchool.NewPhone();
        var first = await Add(teacher, school.PupilId, wrong).Read<InviteCodeResponse>();
        var edit = new { fullName = "Ngozi Obi", phone = right, relationship = "Guardian" };

        await api.LoginAs(school.OtherTeacherId, school.Id).Put($"/invites/{first.InviteId}", edit)
            .Is(HttpStatusCode.NotFound);
        var second = await teacher.Put($"/invites/{first.InviteId}", edit).Read<InviteCodeResponse>();

        await teacher.Put($"/invites/{first.InviteId}", edit).Is(HttpStatusCode.Conflict, "only once");
        await Accept(first.Code, wrong).Is(HttpStatusCode.BadRequest);
        await Accept(first.Code, right).Is(HttpStatusCode.BadRequest);
        await Accept(second.Code, right).Is(HttpStatusCode.OK);
        var parents = await teacher.Get<List<ParentResponse>>($"/students/{school.PupilId}/parents");
        Assert.Equal(Relationship.Guardian, parents.Single(row => row.Phone == right).Relationship);
    }

    [Fact]
    public async Task An_unlinked_parent_loses_the_child_at_once()
    {
        var school = await TestSchool.Create(api, Stop);
        var parent = api.LoginAs(school.ParentId, school.Id);
        Assert.Equal(HttpStatusCode.OK, await parent.Status($"/students/{school.PupilId}"));

        await api.LoginAs(school.TeacherId, school.Id)
            .Delete($"/students/{school.PupilId}/parents/{school.ParentId}").Is(HttpStatusCode.OK);

        Assert.Equal(HttpStatusCode.Forbidden, await parent.Status($"/students/{school.PupilId}"));
    }
}
