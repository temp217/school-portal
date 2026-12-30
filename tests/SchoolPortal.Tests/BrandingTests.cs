using System.Net.Http.Headers;
using SchoolPortal.Api.Shared.Files;

namespace SchoolPortal.Tests;

public class BrandingTests(ApiFixture api)
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];
    private static readonly object Colours = new
    {
        primary = "#0B5D3B", secondary = "#F2B705", accent = "#D9480F", background = "#FFFFFF", text = "#1a1a1a"
    };
    private static CancellationToken Stop => TestContext.Current.CancellationToken;

    private static Task<HttpResponseMessage> PutLogo(HttpClient client, byte[] bytes)
    {
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        return client.PutAsync("/school/logo", new MultipartFormDataContent { { file, "file", "logo.png" } }, Stop);
    }

    private string KeyOf(SchoolResponse school) => school.LogoUrl!["https://files.test/".Length..];

    [Fact]
    public async Task The_proprietor_sets_replaces_and_removes_the_logo()
    {
        var school = await TestSchool.Create(api, Stop);
        var owner = api.LoginAs(school.ProprietorId, school.Id);
        Assert.Null((await owner.Get<SchoolResponse>("/school")).LogoUrl);

        var first = await PutLogo(owner, Png).Read<SchoolResponse>();
        Assert.StartsWith($"school-{first.JoinCode}/logo/", KeyOf(first));
        Assert.Equal(FileAccessLevel.Public, api.Files.Saved[KeyOf(first)].Access);
        Assert.Equal(first.LogoUrl,
            (await api.LoginAs(school.ParentId, school.Id).Get<SchoolResponse>("/school")).LogoUrl);

        // The folder stays the same when the school gets a new name.
        await owner.Put("/school", new { name = "New Name" }).Is(HttpStatusCode.OK);
        var second = await PutLogo(owner, Png).Read<SchoolResponse>();
        Assert.StartsWith($"school-{first.JoinCode}/logo/", KeyOf(second));
        Assert.NotEqual(first.LogoUrl, second.LogoUrl);
        Assert.False(api.Files.Saved.ContainsKey(KeyOf(first)));

        await owner.Delete("/school/logo").Is(HttpStatusCode.OK);
        Assert.Null((await owner.Get<SchoolResponse>("/school")).LogoUrl);
        Assert.False(api.Files.Saved.ContainsKey(KeyOf(second)));
    }

    [Fact]
    public async Task A_logo_must_be_a_small_enough_image()
    {
        var school = await TestSchool.Create(api, Stop);
        var owner = api.LoginAs(school.ProprietorId, school.Id);

        await PutLogo(owner, "<svg onload='x'>"u8.ToArray()).Is(HttpStatusCode.BadRequest, "JPEG, PNG or WebP");
        await PutLogo(owner, [.. Png, .. new byte[ImageFile.MaxBytes]]).Is(HttpStatusCode.BadRequest, "larger than 5 MB");
    }

    [Fact]
    public async Task The_proprietor_sets_and_removes_the_colours()
    {
        var school = await TestSchool.Create(api, Stop);
        var owner = api.LoginAs(school.ProprietorId, school.Id);

        await owner.Put("/school/theme", Colours).Is(HttpStatusCode.OK);
        Assert.Equal(new ThemeResponse("#0B5D3B", "#F2B705", "#D9480F", "#FFFFFF", "#1a1a1a"),
            (await api.LoginAs(school.ParentId, school.Id).Get<SchoolResponse>("/school")).Theme);

        await owner.Delete("/school/theme").Is(HttpStatusCode.OK);
        Assert.Null((await owner.Get<SchoolResponse>("/school")).Theme);
    }

    [Theory]
    [InlineData("red")]
    [InlineData("#FFF")]
    [InlineData("#12345G")]
    [InlineData("#123456;}")]
    public async Task A_wrong_colour_is_refused(string colour)
    {
        var school = await TestSchool.Create(api, Stop);
        await api.LoginAs(school.ProprietorId, school.Id).Put("/school/theme", new
        {
            primary = colour, secondary = "#F2B705", accent = "#D9480F", background = "#FFFFFF", text = "#1A1A1A"
        }).Is(HttpStatusCode.BadRequest, "Use a colour like");
    }

    [Fact]
    public async Task Missing_or_unknown_colour_names_are_refused()
    {
        var school = await TestSchool.Create(api, Stop);
        var owner = api.LoginAs(school.ProprietorId, school.Id);

        await owner.Put("/school/theme", new { primary = "#0B5D3B" }).Is(HttpStatusCode.BadRequest);
        await owner.Put("/school/theme", new
        {
            primary = "#0B5D3B", secondary = "#F2B705", accent = "#D9480F", background = "#FFFFFF", text = "#1A1A1A",
            button = "#000000"
        }).Is(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Nobody_else_can_change_the_branding_and_another_school_is_not_affected()
    {
        var mine = await TestSchool.Create(api, Stop);
        var theirs = await TestSchool.Create(api, Stop);
        foreach (var person in new[] { mine.HeadId, mine.TeacherId, mine.OfficeId, mine.GateId, mine.ParentId })
        {
            var client = api.LoginAs(person, mine.Id);
            await PutLogo(client, Png).Is(HttpStatusCode.Forbidden);
            await client.Put("/school/theme", Colours).Is(HttpStatusCode.Forbidden);
            await client.Delete("/school/logo").Is(HttpStatusCode.Forbidden);
            await client.Delete("/school/theme").Is(HttpStatusCode.Forbidden);
        }
        // The other school's id in the token does not help, because they are not a member there.
        await api.LoginAs(mine.ProprietorId, theirs.Id).Put("/school/theme", Colours).Is(HttpStatusCode.Forbidden);

        var owner = api.LoginAs(mine.ProprietorId, mine.Id);
        await owner.Put("/school/theme", Colours).Is(HttpStatusCode.OK);
        await PutLogo(owner, Png).Is(HttpStatusCode.OK);
        var other = await api.LoginAs(theirs.ProprietorId, theirs.Id).Get<SchoolResponse>("/school");
        Assert.Null(other.Theme);
        Assert.Null(other.LogoUrl);
    }

    [Fact]
    public async Task Anybody_can_see_the_branding_behind_a_school_code_and_nothing_private()
    {
        var school = await TestSchool.Create(api, Stop);
        var owner = api.LoginAs(school.ProprietorId, school.Id);
        await owner.Put("/school", new { name = "Hope School", address = "12 Secret Road" }).Is(HttpStatusCode.OK);
        await owner.Put("/school/theme", Colours).Is(HttpStatusCode.OK);
        var saved = await PutLogo(owner, Png).Read<SchoolResponse>();

        // People type the code in small letters too.
        var response = await api.CreateClient().GetAsync($"/branding/{saved.JoinCode.ToLowerInvariant()}", Stop);

        Assert.Equal(new BrandingResponse(school.Id, "Hope School", saved.JoinCode, saved.LogoUrl, saved.Theme),
            await response.Read<BrandingResponse>());
        Assert.DoesNotContain("Secret Road", await response.Content.ReadAsStringAsync(Stop));
    }

    [Fact]
    public async Task An_unknown_or_paused_school_has_no_branding()
    {
        var school = await TestSchool.Create(api, Stop);
        var client = api.CreateClient();
        await using var db = api.OpenDatabase(null);
        var row = await db.Schools.SingleAsync(item => item.Id == school.Id, Stop);
        Assert.Equal(HttpStatusCode.OK, await client.Status($"/branding/{row.JoinCode}"));

        row.Status = SchoolStatus.Paused;
        await db.SaveChangesAsync(Stop);

        await client.GetAsync($"/branding/{row.JoinCode}", Stop).Is(HttpStatusCode.NotFound, "Check the code");
        await client.GetAsync("/branding/NOSUCH", Stop).Is(HttpStatusCode.NotFound, "Check the code");
    }

    [Theory]
    [InlineData("http://localhost:8081", true)]
    [InlineData("https://somewhere-else.test", false)]
    public async Task Only_a_listed_web_address_can_call_the_api_from_a_browser(string origin, bool allowed)
    {
        // The question a browser asks first, and then an error answer, which the page must be able to read.
        var ask = new HttpRequestMessage(HttpMethod.Options, "/school/theme");
        ask.Headers.Add("Access-Control-Request-Method", "PUT");
        ask.Headers.Add("Access-Control-Request-Headers", "authorization,content-type");
        foreach (var request in new[] { ask, new HttpRequestMessage(HttpMethod.Get, "/school") })
        {
            request.Headers.Add("Origin", origin);
            var response = await api.CreateClient().SendAsync(request, Stop);
            Assert.Equal(allowed, response.Headers.TryGetValues("Access-Control-Allow-Origin", out var found)
                && found.Single() == origin);
        }
    }

    [Fact]
    public async Task Pupil_photos_are_private_and_in_the_schools_folder()
    {
        var school = await TestSchool.Create(api, Stop);
        var file = new ByteArrayContent(Png);
        await api.LoginAs(school.TeacherId, school.Id).Post($"/students/{school.PupilId}/photos",
            new MultipartFormDataContent { { file, "file", "photo.png" } }).Is(HttpStatusCode.OK);

        var joinCode = (await api.LoginAs(school.ProprietorId, school.Id).Get<SchoolResponse>("/school")).JoinCode;
        var saved = Assert.Single(api.Files.Saved, row => row.Key.Contains(school.PupilId.ToString()));
        Assert.StartsWith($"school-{joinCode}/students/{school.PupilId}/", saved.Key);
        Assert.Equal(FileAccessLevel.Private, saved.Value.Access);
    }

    [Theory]
    [InlineData("Hope School", "hope-school-AB12CD")]
    [InlineData("St. Mary's / Ibadan", "st-mary-s-ibadan-AB12CD")]
    [InlineData("../..", "school-AB12CD")]
    public void A_folder_name_is_safe(string name, string expected) =>
        Assert.Equal(expected, SchoolFolders.NameFor(name, "AB12CD"));
}
