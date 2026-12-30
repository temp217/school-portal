using SchoolPortal.Api.Modules.Identity;
using SchoolPortal.Api.Modules.Schools;
using SchoolPortal.Api.Shared.Domain;

namespace SchoolPortal.Api.Modules.Students;

public enum StudentStatus { Active, Left, Finished }
public enum Gender { Female, Male }
public enum Relationship { Mother, Father, Guardian }

public class Student : SchoolEntity
{
    public required string AdmissionNo { get; set; }
    public required string FirstName { get; set; }
    public required string LastName { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public Gender? Gender { get; set; }

    /// <summary>The code on the ID card. A random value, never the admission number.</summary>
    public string? CardCode { get; set; }
    public StudentStatus Status { get; set; } = StudentStatus.Active;

    /// <summary>The photo shown beside the pupil's name.</summary>
    public Guid? MainPhotoId { get; set; }
    public StudentPhoto? MainPhoto { get; set; }

    public List<StudentPhoto> Photos { get; } = [];
    public List<StudentParent> Parents { get; } = [];
    public List<Enrolment> Enrolments { get; } = [];
}

public class StudentPhoto : SchoolEntity
{
    public Guid StudentId { get; set; }
    public Student Student { get; set; } = null!;

    /// <summary>Where the file is in private storage. Not a public link.</summary>
    public required string FileKey { get; set; }
    public string? Caption { get; set; }
    public DateOnly? TakenOn { get; set; }
    public Guid UploadedById { get; set; }
    public User UploadedBy { get; set; } = null!;
    public bool IsHidden { get; set; }
}

/// <summary>This link decides which children a parent can see. No row here means no access.</summary>
public class StudentParent : SchoolEntity
{
    public Guid StudentId { get; set; }
    public Student Student { get; set; } = null!;
    public Guid ParentId { get; set; }
    public User Parent { get; set; } = null!;
    public Relationship Relationship { get; set; }
    public bool CanPickUp { get; set; }
    public bool GetsSms { get; set; } = true;

    /// <summary>The teacher who made the link.</summary>
    public Guid AddedById { get; set; }
    public User AddedBy { get; set; } = null!;

    /// <summary>When the parent agreed to the school using the child's data.</summary>
    public DateTimeOffset? ConsentAt { get; set; }
}
