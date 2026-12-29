using SchoolPortal.Api.Modules.Identity;
using SchoolPortal.Api.Modules.Schools;
using SchoolPortal.Api.Modules.Students;
using SchoolPortal.Api.Shared.Domain;

namespace SchoolPortal.Api.Modules.Results;

/// <summary>One Excel file for one class. Each sheet in it becomes one SubjectTest.</summary>
public class ScoreUpload : SchoolEntity
{
    public required string FileName { get; set; }
    public Guid ClassId { get; set; }
    public SchoolClass Class { get; set; } = null!;
    public Guid TermId { get; set; }
    public Term Term { get; set; } = null!;
    public Guid UploadedById { get; set; }
    public User UploadedBy { get; set; } = null!;
    public int SheetCount { get; set; }
    public int RowsSent { get; set; }
    public int RowsSkipped { get; set; }
    public List<SubjectTest> Tests { get; } = [];
}

/// <summary>The table is Tests. Named SubjectTest so it is not mistaken for a unit test.</summary>
public class SubjectTest : SchoolEntity
{
    public Guid ClassId { get; set; }
    public SchoolClass Class { get; set; } = null!;
    public Guid SubjectId { get; set; }
    public Subject Subject { get; set; } = null!;
    public Guid TermId { get; set; }
    public Term Term { get; set; } = null!;
    public required string Title { get; set; }
    public decimal MaxScore { get; set; } = 20;

    /// <summary>Empty when the teacher typed the scores instead of uploading them.</summary>
    public Guid? ScoreUploadId { get; set; }
    public ScoreUpload? ScoreUpload { get; set; }
    public List<TestScore> Scores { get; } = [];
}

public class TestScore : SchoolEntity
{
    public Guid TestId { get; set; }
    public SubjectTest Test { get; set; } = null!;
    public Guid StudentId { get; set; }
    public Student Student { get; set; } = null!;
    public decimal Score { get; set; }
    public string? Comment { get; set; }
}

public class TermResult : SchoolEntity
{
    public Guid StudentId { get; set; }
    public Student Student { get; set; } = null!;
    public Guid TermId { get; set; }
    public Term Term { get; set; } = null!;
    public decimal Average { get; set; }
    public string? TeacherComment { get; set; }
    public string? HeadComment { get; set; }

    /// <summary>Set by the head. Scores cannot change after this unless the head reopens it.</summary>
    public DateTimeOffset? ApprovedAt { get; set; }
    public Guid? ApprovedById { get; set; }
    public User? ApprovedBy { get; set; }

    /// <summary>Empty means parents cannot see it yet.</summary>
    public DateTimeOffset? ReleasedAt { get; set; }
    public List<ResultLine> Lines { get; } = [];
}

public class ResultLine : SchoolEntity
{
    public Guid TermResultId { get; set; }
    public TermResult TermResult { get; set; } = null!;
    public Guid SubjectId { get; set; }
    public Subject Subject { get; set; } = null!;

    /// <summary>Usually out of 40.</summary>
    public decimal TestTotal { get; set; }

    /// <summary>Usually out of 60. Empty until the teacher enters it, which is not the same as zero.</summary>
    public decimal? ExamScore { get; set; }
    public required string Grade { get; set; }
}
