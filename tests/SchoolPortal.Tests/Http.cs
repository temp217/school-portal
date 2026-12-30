using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using SchoolPortal.Api.Shared.Responses;

namespace SchoolPortal.Tests;

/// <summary>Short ways to call the API and check the answer.</summary>
public static class Http
{
    private static readonly JsonSerializerOptions Json =
        new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private static CancellationToken Stop => TestContext.Current.CancellationToken;

    public static Task<HttpResponseMessage> Post(this HttpClient client, string url, object? body = null) =>
        client.PostAsync(url, body as HttpContent ?? JsonContent.Create(body ?? new { }, options: Json), Stop);

    public static Task<HttpResponseMessage> Put(this HttpClient client, string url, object body) =>
        client.PutAsJsonAsync(url, body, Json, Stop);

    public static Task<HttpResponseMessage> Delete(this HttpClient client, string url) =>
        client.DeleteAsync(url, Stop);

    public static async Task<T> Get<T>(this HttpClient client, string url) =>
        await (await client.GetAsync(url, Stop)).Read<T>();

    public static async Task<HttpStatusCode> Status(this HttpClient client, string url) =>
        (await client.GetAsync(url, Stop)).StatusCode;

    public static async Task<T> Read<T>(this HttpResponseMessage response)
    {
        await response.Is(HttpStatusCode.OK);
        return (await response.Envelope<T>()).Data!;
    }

    /// <summary>The whole answer: status, message, data and errors.</summary>
    public static async Task<ApiResponse<T>> Envelope<T>(this HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<ApiResponse<T>>(Json, Stop))!;

    /// <summary>Shows the answer's text when the status is wrong, so a failure explains itself.</summary>
    public static async Task Is(this HttpResponseMessage response, HttpStatusCode expected, string? text = null)
    {
        var body = await response.Content.ReadAsStringAsync(Stop);
        Assert.True(expected == response.StatusCode, $"Expected {expected}, got {response.StatusCode}: {body}");
        if (text is not null)
            Assert.Contains(text, body);
    }

    public static async Task Is(this Task<HttpResponseMessage> response, HttpStatusCode expected, string? text = null) =>
        await (await response).Is(expected, text);

    public static async Task<T> Read<T>(this Task<HttpResponseMessage> response) => await (await response).Read<T>();
}
