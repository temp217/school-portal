using Microsoft.AspNetCore.Hosting;

namespace SchoolPortal.Tests;

public class SwaggerTests(ApiFixture api)
{
    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("true", HttpStatusCode.OK)]
    public async Task A_live_server_shows_swagger_only_when_it_is_turned_on(string? enabled, HttpStatusCode expected)
    {
        await using var host = api.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            if (enabled is not null)
                builder.UseSetting("Swagger:Enabled", enabled);
        });
        var client = host.CreateClient();

        Assert.Equal(expected, await client.Status("/swagger/index.html"));
        Assert.Equal(expected, await client.Status("/openapi/v1.json"));
        // Showing the page must not open the data.
        Assert.Equal(HttpStatusCode.Unauthorized, await client.Status("/students"));
    }
}
