namespace SchoolPortal.Api.Modules.Notifications;

/// <summary>Sends the alerts that are waiting, one school at a time.</summary>
public sealed class AlertDispatcher(
    AppDbContext db, SchoolDatabase schools, IPushSender push, SchoolClock clock, ILogger<AlertDispatcher> log)
{
    public const int MaxAttempts = 5;
    private const int BatchSize = 100;
    private static readonly TimeSpan ClaimTime = TimeSpan.FromMinutes(2);

    public async Task SendWaiting(CancellationToken stop)
    {
        // Schools has no school filter. Each school is then opened with its own filter.
        foreach (var schoolId in await db.Schools.Select(row => row.Id).ToListAsync(stop))
        {
            await using var school = schools.Open(schoolId);
            await SendWaiting(school, stop);
        }
    }

    private async Task SendWaiting(AppDbContext school, CancellationToken stop)
    {
        var now = clock.Now;
        var waiting = await school.Alerts.AsNoTracking()
            .Where(row => row.Status == AlertStatus.Queued && row.NextAttemptAt <= now)
            .OrderBy(row => row.NextAttemptAt).Take(BatchSize).ToListAsync(stop);

        foreach (var alert in waiting)
        {
            // Claim it first. If the server stops halfway, it becomes free again after ClaimTime, so
            // an alert is never lost. In rare cases it can be sent twice.
            var row = school.Alerts.Where(item => item.Id == alert.Id && item.Status == AlertStatus.Queued
                && item.Attempts == alert.Attempts);
            var attempt = alert.Attempts + 1;
            var claimed = await row.ExecuteUpdateAsync(set => set
                .SetProperty(item => item.Attempts, attempt)
                .SetProperty(item => item.NextAttemptAt, clock.Now + ClaimTime), stop);
            if (claimed == 1)
                await SendOne(school, alert, attempt, stop);
        }
    }

    private async Task SendOne(AppDbContext school, Alert alert, int attempt, CancellationToken stop)
    {
        var row = school.Alerts.Where(item => item.Id == alert.Id);
        // Devices belong to a person, not a school. This reads only the parent this alert is for.
        var phones = await school.Devices.Where(device => device.UserId == alert.ParentId)
            .Select(device => device.PushToken).ToListAsync(stop);
        if (phones.Count == 0)
        {
            await row.ExecuteUpdateAsync(set => set.SetProperty(item => item.Status, AlertStatus.Failed)
                .SetProperty(item => item.LastError, "This parent has no phone set up for push alerts."), stop);
            return;
        }

        string? error = null;
        var sent = 0;
        foreach (var phone in phones)
        {
            try
            {
                await push.Send(phone, alert.Title, alert.Body, stop);
                sent++;
            }
            catch (PhoneGoneException problem)
            {
                error = problem.Message;
                await school.Devices.Where(device => device.PushToken == phone).ExecuteDeleteAsync(stop);
            }
            catch (Exception problem) when (!stop.IsCancellationRequested)
            {
                error = problem.Message.Length > 1000 ? problem.Message[..1000] : problem.Message;
                log.LogWarning(problem, "Alert {AlertId} failed on try {Attempt}", alert.Id, attempt);
            }
        }

        // Reaching one of the parent's phones is enough. Trying again would repeat it on that phone.
        if (sent > 0)
            await row.ExecuteUpdateAsync(set => set.SetProperty(item => item.Status, AlertStatus.Sent)
                .SetProperty(item => item.SentAt, clock.Now), stop);
        else if (attempt >= MaxAttempts)
            await row.ExecuteUpdateAsync(set => set.SetProperty(item => item.Status, AlertStatus.Failed)
                .SetProperty(item => item.LastError, error), stop);
        else
            // Wait 1, 2, 4, then 8 minutes.
            await row.ExecuteUpdateAsync(set => set.SetProperty(item => item.LastError, error)
                .SetProperty(item => item.NextAttemptAt, clock.Now + TimeSpan.FromMinutes(1 << (attempt - 1))), stop);
    }
}

/// <summary>Runs the dispatcher every few seconds while the API is running.</summary>
public sealed class AlertJob(IServiceScopeFactory scopes, ILogger<AlertJob> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        while (await timer.WaitForNextTickAsync(stop))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<AlertDispatcher>().SendWaiting(stop);
            }
            catch (Exception problem) when (!stop.IsCancellationRequested)
            {
                // The database may be down for a moment. The alerts are saved, so try again next time.
                log.LogError(problem, "Sending alerts failed");
            }
        }
    }
}
