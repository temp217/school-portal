using System.Text.Json;

namespace SchoolPortal.Tests;

/// <summary>Every JSON answer has a status, a message and data, so the apps can read them all alike.</summary>
public class ResponseTests(ApiFixture api)
{
    [Theory]
    [InlineData("40P01", true)]
    [InlineData("23505", false)]
    public void A_deadlock_is_told_apart_from_other_errors(string code, bool expected)
    {
        var inside = new Npgsql.PostgresException("text", "ERROR", "ERROR", code);

        Assert.Equal(expected, SchoolPortal.Api.Shared.ErrorHandling.IsDeadlock(new DbUpdateConcurrencyException("outside", inside)));
        Assert.Equal(expected, SchoolPortal.Api.Shared.ErrorHandling.IsDeadlock(inside));
    }

    private static CancellationToken Stop => TestContext.Current.CancellationToken;

    private static async Task<JsonElement> Check(HttpResponseMessage response, HttpStatusCode code)
    {
        Assert.Equal(code, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Stop)).RootElement;
        Assert.Equal((int)code < 400, json.GetProperty("status").GetBoolean());
        Assert.NotEmpty(json.GetProperty("message").GetString()!);
        Assert.True(json.TryGetProperty("data", out var data));
        if ((int)code >= 400)
            Assert.Equal(JsonValueKind.Null, data.ValueKind);
        return json;
    }

    [Fact]
    public async Task Answers_with_and_without_data_have_the_same_shape()
    {
        var school = await TestSchool.Create(api, Stop);
        var head = api.LoginAs(school.HeadId, school.Id);

        var list = await Check(await head.GetAsync("/subjects", Stop), HttpStatusCode.OK);
        Assert.Equal("English", list.GetProperty("data")[0].GetProperty("name").GetString());
        Assert.False(list.TryGetProperty("errors", out _));

        var nothing = await Check(await head.Put($"/classes/{school.ClassId}", new { name = "Primary 7" }), HttpStatusCode.OK);
        Assert.Equal(JsonValueKind.Null, nothing.GetProperty("data").ValueKind);
    }

    [Fact]
    public async Task Every_kind_of_error_has_the_same_shape()
    {
        var school = await TestSchool.Create(api, Stop);
        var head = api.LoginAs(school.HeadId, school.Id);
        var parent = api.LoginAs(school.ParentId, school.Id);
        var nobody = api.CreateClient();

        await Check(await nobody.GetAsync("/subjects", Stop), HttpStatusCode.Unauthorized);
        await Check(await parent.GetAsync("/subjects", Stop), HttpStatusCode.Forbidden);
        await Check(await head.GetAsync($"/students/{Guid.NewGuid()}", Stop), HttpStatusCode.NotFound);
        await Check(await head.GetAsync("/no-such-address", Stop), HttpStatusCode.NotFound);
        await Check(await nobody.GetAsync("/photos/wrong", Stop), HttpStatusCode.NotFound);

        var login = await Check(await nobody.Post("/auth/login", new { phone = TestSchool.NewPhone(), password = "wrong-one" }),
            HttpStatusCode.Unauthorized);
        Assert.Equal("The phone number or password is wrong.", login.GetProperty("message").GetString());

        var missing = await Check(await nobody.Post("/auth/login", new { phone = "+2348000000000" }), HttpStatusCode.BadRequest);
        Assert.Contains("missing or wrong value", missing.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Wrong_fields_are_listed_by_name()
    {
        var answer = await Check(await api.CreateClient().Post("/auth/login", new { phone = "0801", password = "x" }),
            HttpStatusCode.BadRequest);

        Assert.Contains(answer.GetProperty("errors").EnumerateObject(),
            field => field.Name.Equals("phone", StringComparison.OrdinalIgnoreCase) && field.Value.GetArrayLength() == 1);
    }

    [Fact]
    public async Task Swagger_shows_the_shape_with_the_real_type_of_data()
    {
        var root = JsonDocument.Parse(await api.CreateClient().GetStringAsync("/openapi/v1.json", Stop)).RootElement;
        foreach (var path in root.GetProperty("paths").EnumerateObject())
            foreach (var action in path.Value.EnumerateObject().Where(row => row.Value.ValueKind == JsonValueKind.Object))
                Assert.False(action.Value.GetProperty("responses").TryGetProperty("204", out _), path.Name);

        Assert.Contains(root.GetProperty("components").GetProperty("schemas").EnumerateObject(),
            schema => schema.Name.StartsWith("ApiResponse") && schema.Name.Contains("SessionResponse"));
    }
}
