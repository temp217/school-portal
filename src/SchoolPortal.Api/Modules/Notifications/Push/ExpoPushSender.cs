using System.Net.Http.Headers;

namespace SchoolPortal.Api.Modules.Notifications;

/// <summary>
/// Sends real alerts through Expo, which passes them to Google and Apple. Used only when Push:Sender
/// is "Expo". Expo saying ok means that it took the message, not that the phone has shown it.
/// </summary>
public sealed class ExpoPushSender(HttpClient http, IConfiguration configuration) : IPushSender
{
    private const string Address = "https://exp.host/--/api/v2/push/send";

    public async Task Send(string pushToken, string title, string body, CancellationToken stop)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Address)
        {
            Content = JsonContent.Create(new[]
            {
                new { to = pushToken, title, body, sound = "default", priority = "high", channelId = "default" }
            })
        };
        // Only needed when the Expo account asks for it, which stops others from sending to our phones.
        if (configuration["Push:ExpoAccessToken"] is { Length: > 0 } token)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await http.SendAsync(request, stop);
        response.EnsureSuccessStatusCode();
        var ticket = (await response.Content.ReadFromJsonAsync<Answer>(stop))?.Data?.FirstOrDefault();
        if (ticket?.Details?.Error == "DeviceNotRegistered")
            throw new PhoneGoneException();
        if (ticket?.Status != "ok")
            throw new HttpRequestException($"Expo refused the alert: {ticket?.Message ?? "no reason given"}");
    }

    private sealed record Answer(List<Ticket>? Data);
    private sealed record Ticket(string Status, string? Message, TicketDetails? Details);
    private sealed record TicketDetails(string? Error);
}

/// <summary>The app was removed from this phone, or alerts were turned off. Never send to it again.</summary>
public sealed class PhoneGoneException() : Exception("This phone no longer accepts alerts.");
