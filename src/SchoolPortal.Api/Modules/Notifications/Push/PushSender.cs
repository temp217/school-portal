namespace SchoolPortal.Api.Modules.Notifications;

/// <summary>Sends one alert to one phone. Throw when it fails, and the job tries again later.</summary>
public interface IPushSender
{
    Task Send(string pushToken, string title, string body, CancellationToken stop);
}

/// <summary>For development. It only writes to the log, so no real message is ever sent.</summary>
public sealed class FakePushSender(ILogger<FakePushSender> log) : IPushSender
{
    public Task Send(string pushToken, string title, string body, CancellationToken stop)
    {
        log.LogInformation("Fake push: {Title}. {Body}", title, body);
        return Task.CompletedTask;
    }
}
