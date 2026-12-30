using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;

namespace SchoolPortal.Tests;

/// <summary>Goes through every endpoint, so a new one without a proper rule fails here.</summary>
public partial class AccessTests(ApiFixture api)
{
    private static CancellationToken Stop => TestContext.Current.CancellationToken;

    [GeneratedRegex(@"\{(\w+)[^}]*\}")]
    private static partial Regex RouteValue();

    private List<(string Method, string Route, EndpointMetadataCollection Metadata)> AllEndpoints() =>
        [.. api.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().Select(row =>
            (row.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods[0], row.RoutePattern.RawText!, row.Metadata))];

    /// <summary>Calls every route that names a class or child, and returns those that did not say 403.</summary>
    private async Task<List<string>> NotForbidden(HttpClient client, Guid classId, Guid studentId, bool childRoutesOnly = false)
    {
        var routes = AllEndpoints().Where(row => row.Route.Contains("{studentId")
            || (!childRoutesOnly && row.Route.Contains("{classId"))).ToList();
        Assert.True(routes.Count >= 12);
        var problems = new List<string>();
        foreach (var (method, route, _) in routes)
        {
            var url = RouteValue().Replace(route, match => match.Groups[1].Value switch
            {
                "classId" => classId.ToString(), "studentId" => studentId.ToString(), _ => Guid.NewGuid().ToString()
            });
            var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), url), Stop);
            if (response.StatusCode != HttpStatusCode.Forbidden)
                problems.Add($"{method} {route}: {response.StatusCode}");
        }
        return problems;
    }

    [Fact]
    public void Only_these_endpoints_are_open_without_a_login()
    {
        var open = AllEndpoints().Where(row => row.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(row => row.Route.TrimEnd('/')).Order();

        Assert.Equal(["/auth/accept-invite", "/auth/login", "/auth/refresh", "/branding/{joinCode}", "/health",
            "/openapi/{documentName}.json", "/photos/{token}"], open);
        Assert.All(AllEndpoints(), row => Assert.True(row.Metadata.GetMetadata<IAllowAnonymous>() is not null
            || row.Metadata.GetMetadata<IAuthorizeData>() is not null, row.Route));
    }

    [Fact]
    public async Task Every_other_endpoint_says_401_without_a_login()
    {
        var client = api.CreateClient();
        foreach (var (method, route, _) in AllEndpoints().Where(
            row => row.Metadata.GetMetadata<IAllowAnonymous>() is null))
        {
            var url = RouteValue().Replace(route, _ => Guid.NewGuid().ToString());
            var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), url), Stop);
            Assert.True(response.StatusCode == HttpStatusCode.Unauthorized, $"{method} {route}: {response.StatusCode}");
        }
    }

    [Fact]
    public async Task A_parent_cannot_open_or_change_another_childs_record()
    {
        var school = await TestSchool.Create(api, Stop);

        Assert.Empty(await NotForbidden(
            api.LoginAs(school.ParentId, school.Id), school.OtherClassId, school.OtherClassPupilId));
    }

    [Fact]
    public async Task A_teacher_cannot_open_or_change_another_class()
    {
        var school = await TestSchool.Create(api, Stop);

        Assert.Empty(await NotForbidden(
            api.LoginAs(school.TeacherId, school.Id), school.OtherClassId, school.OtherClassPupilId));
    }

    [Fact]
    public async Task Nobody_can_reach_another_schools_classes_or_children()
    {
        var mine = await TestSchool.Create(api, Stop);
        var theirs = await TestSchool.Create(api, Stop);

        foreach (var person in new[] { mine.ParentId, mine.TeacherId, mine.GateId })
        {
            Assert.Empty(await NotForbidden(api.LoginAs(person, mine.Id), theirs.ClassId, theirs.PupilId));
            // The other school's id in the token does not help, because they are not a member there.
            Assert.Empty(await NotForbidden(api.LoginAs(person, theirs.Id), theirs.ClassId, theirs.PupilId));
        }
    }

    [Fact]
    public async Task A_proprietor_or_head_gets_nothing_from_another_school()
    {
        var mine = await TestSchool.Create(api, Stop);
        var theirs = await TestSchool.Create(api, Stop);

        foreach (var person in new[] { mine.ProprietorId, mine.HeadId })
        {
            var client = api.LoginAs(person, mine.Id);
            Assert.Empty(await client.Get<List<StudentResponse>>($"/classes/{theirs.ClassId}/students"));
            Assert.Empty(await client.Get<List<TermResultResponse>>($"/classes/{theirs.ClassId}/results"));
            Assert.Empty(await client.Get<List<TestResponse>>($"/classes/{theirs.ClassId}/tests"));
            Assert.Empty(await client.Get<List<PhotoResponse>>($"/students/{theirs.PupilId}/photos"));
            Assert.Empty(await client.Get<List<ParentResponse>>($"/students/{theirs.PupilId}/parents"));
            Assert.Equal(HttpStatusCode.NotFound, await client.Status($"/students/{theirs.PupilId}"));
            // The proprietor may not change pupils at all, so they are stopped before anything is looked up.
            var isHead = person == mine.HeadId;
            await client.Post($"/students/{theirs.PupilId}/leave")
                .Is(isHead ? HttpStatusCode.NotFound : HttpStatusCode.Forbidden);
            await client.Put($"/classes/{theirs.ClassId}", new { name = "Taken" }).Is(HttpStatusCode.NotFound);
            await client.Post($"/classes/{theirs.ClassId}/enrolments", new { studentIds = new[] { mine.PupilId } })
                .Is(isHead ? HttpStatusCode.NotFound : HttpStatusCode.Forbidden);
            await client.Post($"/classes/{mine.ClassId}/enrolments", new { studentIds = new[] { theirs.PupilId } })
                .Is(isHead ? HttpStatusCode.BadRequest : HttpStatusCode.Forbidden);
            await client.Post($"/classes/{mine.ClassId}/teachers", new { teacherId = theirs.TeacherId })
                .Is(HttpStatusCode.BadRequest);
        }
    }

    [Fact]
    public async Task Answers_never_contain_secret_fields()
    {
        var json = await api.CreateClient().GetStringAsync("/openapi/v1.json", Stop);

        Assert.DoesNotContain("passwordHash", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("codeHash", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("fileKey", json, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"bearer\"", json);
        Assert.Equal(HttpStatusCode.OK, await api.CreateClient().Status("/swagger/index.html"));
    }
}
