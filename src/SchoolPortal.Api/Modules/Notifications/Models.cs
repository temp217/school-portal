using SchoolPortal.Api.Modules.Identity;
using SchoolPortal.Api.Modules.Schools;
using SchoolPortal.Api.Modules.Students;
using SchoolPortal.Api.Shared.Domain;

namespace SchoolPortal.Api.Modules.Notifications;

public enum AlertType { Arrival, Departure, Absence, Score, Result, Notice }
public enum AlertChannel { Push, Sms }
public enum AlertStatus { Queued, Sent, Failed }
public enum DevicePlatform { Android, Iphone, Web }

public class Notice : SchoolEntity
{
    public required string Title { get; set; }
    public required string Body { get; set; }

    /// <summary>Empty means every parent in the school.</summary>
    public Guid? ClassId { get; set; }
    public SchoolClass? Class { get; set; }
    public bool NeedsReply { get; set; }
    public Guid SentById { get; set; }
    public User SentBy { get; set; } = null!;
    public List<NoticeReply> Replies { get; } = [];
}

/// <summary>A yes or no for one child, such as for an excursion.</summary>
public class NoticeReply : SchoolEntity
{
    public Guid NoticeId { get; set; }
    public Notice Notice { get; set; } = null!;
    public Guid StudentId { get; set; }
    public Student Student { get; set; } = null!;
    public Guid ParentId { get; set; }
    public User Parent { get; set; } = null!;
    public bool Answer { get; set; }
}

/// <summary>
/// One message to one parent. Saved together with the scan or score that caused it,
/// then sent in the background, so an SMS failure never loses the alert.
/// </summary>
public class Alert : SchoolEntity
{
    public Guid ParentId { get; set; }
    public User Parent { get; set; } = null!;
    public Guid? StudentId { get; set; }
    public Student? Student { get; set; }
    public AlertType Type { get; set; }
    public AlertChannel Channel { get; set; }
    public AlertStatus Status { get; set; } = AlertStatus.Queued;
    public required string Title { get; set; }
    public required string Body { get; set; }
    public int Attempts { get; set; }
    public DateTimeOffset? SentAt { get; set; }

    /// <summary>When the background job may try. Moved later after each failure.</summary>
    public DateTimeOffset NextAttemptAt { get; set; }
    public string? LastError { get; set; }
}

/// <summary>A phone that gets push alerts. Belongs to the person, not to a school.</summary>
public class Device : Entity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public required string PushToken { get; set; }
    public DevicePlatform Platform { get; set; }
}
