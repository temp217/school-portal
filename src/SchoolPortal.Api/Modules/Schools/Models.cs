using SchoolPortal.Api.Modules.Identity;
using SchoolPortal.Api.Modules.Students;
using SchoolPortal.Api.Shared.Domain;

namespace SchoolPortal.Api.Modules.Schools;

public enum SchoolStatus { Active, Paused }
public enum TermName { First, Second, Third }

public class School : Entity
{
    public required string Name { get; set; }

    /// <summary>Short code that parents type to find their school.</summary>
    public required string JoinCode { get; set; }
    public string? Address { get; set; }

    /// <summary>The school's folder in file storage. Set by the first upload, and kept if the school is renamed.</summary>
    public string? FileFolder { get; set; }

    /// <summary>The logo, which the apps also use as the background image.</summary>
    public string? LogoKey { get; set; }

    /// <summary>Empty means the default colours of the apps.</summary>
    public SchoolTheme? Theme { get; set; }
    /// <summary>Empty means the usual grades, in GradeScale.Default.</summary>
    public GradingRules? Grading { get; set; }
    public Guid ProprietorId { get; set; }
    public User Proprietor { get; set; } = null!;
    public SchoolStatus Status { get; set; } = SchoolStatus.Active;
}

/// <summary>Colours such as #0B5D3B.</summary>
public class SchoolTheme
{
    public required string Primary { get; set; }
    public required string Secondary { get; set; }
    public required string Accent { get; set; }
    public required string Background { get; set; }
    public required string Text { get; set; }
}

/// <summary>How the school marks. The exam counts for what is left of the 100.</summary>
public class GradingRules
{
    public int TestPart { get; set; }
    public List<GradingRule> Grades { get; set; } = [];
}

/// <summary>A grade, and the lowest total that gets it.</summary>
public class GradingRule
{
    public required string Grade { get; set; }
    public int From { get; set; }
}

public class Term : SchoolEntity
{
    /// <summary>Such as 2026/2027.</summary>
    public required string Session { get; set; }
    public TermName Name { get; set; }
    public DateOnly StartsOn { get; set; }
    public DateOnly EndsOn { get; set; }
    public bool IsCurrent { get; set; }
}

/// <summary>Named SchoolClass because "class" is a C# keyword. The table is Classes.</summary>
public class SchoolClass : SchoolEntity
{
    /// <summary>Such as Primary 5.</summary>
    public required string Name { get; set; }

    /// <summary>A, B or C. Empty text when the class has no arms.</summary>
    public string Arm { get; set; } = "";
    public List<ClassTeacher> Teachers { get; } = [];
    public List<Enrolment> Enrolments { get; } = [];
    public List<ClassSubject> Subjects { get; } = [];
}

public class Subject : SchoolEntity
{
    /// <summary>The Excel sheet for this subject must have the same name.</summary>
    public required string Name { get; set; }
}

/// <summary>A subject that a class does. A class with none chosen does every subject of the school.</summary>
public class ClassSubject : SchoolEntity
{
    public Guid ClassId { get; set; }
    public SchoolClass Class { get; set; } = null!;
    public Guid SubjectId { get; set; }
    public Subject Subject { get; set; } = null!;
}

/// <summary>Who teaches a class in one term. A new term starts with a copy of the term before it.</summary>
public class ClassTeacher : SchoolEntity
{
    public Guid TermId { get; set; }
    public Term Term { get; set; } = null!;
    public Guid ClassId { get; set; }
    public SchoolClass Class { get; set; } = null!;
    public Guid TeacherId { get; set; }
    public User Teacher { get; set; } = null!;

    /// <summary>Empty for the class teacher, who handles every subject.</summary>
    public Guid? SubjectId { get; set; }
    public Subject? Subject { get; set; }
}

/// <summary>Which class a pupil is in for one term, so old results keep their old class.</summary>
public class Enrolment : SchoolEntity
{
    public Guid StudentId { get; set; }
    public Student Student { get; set; } = null!;
    public Guid ClassId { get; set; }
    public SchoolClass Class { get; set; } = null!;
    public Guid TermId { get; set; }
    public Term Term { get; set; } = null!;
}
