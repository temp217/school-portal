using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace SchoolPortal.Tests;

/// <summary>Each host here allows 2 login requests a minute from one address.</summary>
public class RateLimitTests(ApiFixture api)
{
    private const string Header = "CF-Connecting-IP";
    private static CancellationToken Stop => TestContext.Current.CancellationToken;

    private WebApplicationFactory<Program> Host(string? header) => api.WithWebHostBuilder(host =>
    {
        host.UseSetting("RateLimits:RequestsPerMinutePerAddress", "2");
        if (header is not null)
            host.UseSetting("RateLimits:AddressHeader", header);
    });

    private static async Task<HttpStatusCode> Try(HttpClient client, string name, params string[] addresses)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/auth/refresh")
        {
            Content = System.Net.Http.Json.JsonContent.Create(new { refreshToken = "wrong" })
        };
        request.Headers.Add(name, addresses);
        return (await client.SendAsync(request, Stop)).StatusCode;
    }

    [Fact]
    public async Task Each_address_behind_the_proxy_has_its_own_limit()
    {
        await using var host = Host(Header);
        var client = host.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, await Try(client, Header, "203.0.113.1"));
        Assert.Equal(HttpStatusCode.Unauthorized, await Try(client, Header, "203.0.113.1"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await Try(client, Header, "203.0.113.1"));
        Assert.Equal(HttpStatusCode.Unauthorized, await Try(client, Header, "203.0.113.2"));
    }

    [Fact]
    public async Task One_block_of_IPv6_addresses_is_one_caller()
    {
        await using var host = Host(Header);
        var client = host.CreateClient();

        await Try(client, Header, "2001:db8:1:1::1");
        await Try(client, Header, "2001:db8:1:1::2");
        Assert.Equal(HttpStatusCode.TooManyRequests, await Try(client, Header, "2001:db8:1:1:ffff::3"));
        Assert.Equal(HttpStatusCode.Unauthorized, await Try(client, Header, "2001:db8:1:2::1"));
    }

    [Theory]
    [InlineData(null, Header)]
    [InlineData(Header, "X-Forwarded-For")]
    public async Task A_header_that_was_not_chosen_changes_nothing(string? chosen, string sent)
    {
        await using var host = Host(chosen);
        var client = host.CreateClient();

        await Try(client, sent, "203.0.113.1");
        await Try(client, sent, "203.0.113.2");
        Assert.Equal(HttpStatusCode.TooManyRequests, await Try(client, sent, "203.0.113.3"));
    }

    [Fact]
    public async Task Text_that_is_not_one_address_is_not_a_new_caller()
    {
        await using var host = Host(Header);
        var client = host.CreateClient();

        await Try(client, Header, "a");
        await Try(client, Header, "b");
        Assert.Equal(HttpStatusCode.TooManyRequests, await Try(client, Header, "203.0.113.1", "203.0.113.2"));
    }
}
