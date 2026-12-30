namespace SchoolPortal.Api.Modules.Results;

/// <summary>Reads how the current school marks.</summary>
public sealed class GradingService(AppDbContext db, ICurrentSchool school)
{
    /// <summary>To use it for saving scores, read it after locking the class, so that it cannot change in between.</summary>
    public async Task<GradeScale> Get(CancellationToken stop) =>
        // Schools has no school filter, so the id must come from the login.
        (await db.Schools.AsNoTracking().SingleAsync(row => row.Id == school.SchoolId, stop)).Grading is { } rules
            ? new GradeScale(rules.TestPart, [.. rules.Grades.Select(row => new GradeStep(row.Grade, row.From))])
            : GradeScale.Default;

    public Task<bool> HasExamScores(CancellationToken stop) =>
        db.ResultLines.AnyAsync(line => line.ExamScore != null && line.TermResult.Term.IsCurrent, stop);
}
