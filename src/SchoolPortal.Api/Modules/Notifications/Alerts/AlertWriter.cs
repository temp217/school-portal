namespace SchoolPortal.Api.Modules.Notifications;

/// <summary>
/// Adds alerts to the database without saving them, so they are saved in the same transaction as
/// the event that caused them. The background job sends them later.
/// </summary>
public sealed class AlertWriter(AppDbContext db, SchoolClock clock)
{
    /// <summary>One alert for each parent of each child.</summary>
    public async Task AddForChildren(
        IReadOnlyCollection<Guid> studentIds, AlertType type, string title, Func<Guid, string> body,
        CancellationToken stop)
    {
        var links = await db.StudentParents.Where(link => studentIds.Contains(link.StudentId))
            .Select(link => new { link.StudentId, link.ParentId }).ToListAsync(stop);
        foreach (var link in links)
            Add(link.ParentId, link.StudentId, type, title, body(link.StudentId));
    }

    /// <summary>One alert for each person, however many children they have.</summary>
    public void AddForParents(IEnumerable<Guid> parentIds, AlertType type, string title, string body)
    {
        foreach (var parentId in parentIds.Distinct())
            Add(parentId, null, type, title, body);
    }

    private void Add(Guid parentId, Guid? studentId, AlertType type, string title, string body) =>
        db.Alerts.Add(new Alert
        {
            ParentId = parentId, StudentId = studentId, Type = type, Channel = AlertChannel.Push,
            Title = title, Body = body.Length > 1000 ? body[..999] + "…" : body, NextAttemptAt = clock.Now
        });
}
