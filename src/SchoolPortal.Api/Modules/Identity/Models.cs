using SchoolPortal.Api.Modules.Students;
using SchoolPortal.Api.Shared.Domain;

namespace SchoolPortal.Api.Modules.Identity;

public enum SchoolRole { Proprietor, Head, Teacher, Office, Gate, Parent }
public enum MemberStatus { Invited, Active, Removed }

/// <summary>
/// One login for one person. Not tied to a school: a parent can have children in two schools.
/// </summary>
public class User : Entity
{
    public required string FullName { get; set; }

    /// <summary>Used to log in. International format, such as +2348012345678.</summary>
    public required string Phone { get; set; }
    public string? Email { get; set; }

    /// <summary>Empty until the person accepts the invite and sets a password.</summary>
    public string? PasswordHash { get; set; }

    /// <summary>
    /// Filled in while the password is one that somebody else gave them. They can do nothing before they change it,
    /// and it stops working at this time.
    /// </summary>
    public DateTimeOffset? TemporaryPasswordUntil { get; set; }
    public string? PhotoKey { get; set; }
    public DateTimeOffset? LastLoginAt { get; set; }
}

/// <summary>What a person does in one school. A teacher who is also a parent has two rows.</summary>
public class SchoolMember : SchoolEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public SchoolRole Role { get; set; }
    public MemberStatus Status { get; set; } = MemberStatus.Invited;

    /// <summary>The proprietor for teachers, the teacher for parents.</summary>
    public Guid? AddedById { get; set; }
    public User? AddedBy { get; set; }
}

public class Invite : SchoolEntity
{
    public required string FullName { get; set; }
    public required string Phone { get; set; }
    public SchoolRole Role { get; set; }

    /// <summary>The child to link when a parent accepts. Empty for staff.</summary>
    public Guid? StudentId { get; set; }
    public Student? Student { get; set; }
    public Relationship? Relationship { get; set; }
    public bool CanPickUp { get; set; }
    public Guid InvitedById { get; set; }
    public User InvitedBy { get; set; } = null!;

    /// <summary>Only the hash is saved, so a leaked database does not leak working codes.</summary>
    public required string CodeHash { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? AcceptedAt { get; set; }

    /// <summary>An invite can be corrected one time. After that this is filled in.</summary>
    public DateTimeOffset? EditedAt { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
}

/// <summary>
/// Keeps a person logged in. Each one works once and is swapped for a new one in the same session.
/// Using an old one again means it was copied, so the whole session is ended.
/// </summary>
public class RefreshToken : Entity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    /// <summary>The school picked after login. Empty until one is picked.</summary>
    public Guid? SchoolId { get; set; }
    public Guid SessionId { get; set; }
    public required string TokenHash { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? UsedAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
}

/// <summary>Who changed something sensitive: scores, results, parent links.</summary>
public class AuditLog : SchoolEntity
{
    public Guid? UserId { get; set; }
    public User? User { get; set; }
    public required string Action { get; set; }

    /// <summary>The table and id that changed, such as "TestScores/0198...".</summary>
    public required string Record { get; set; }
    public string? Details { get; set; }
}
