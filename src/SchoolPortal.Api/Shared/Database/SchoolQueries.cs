namespace SchoolPortal.Api.Shared.Database;

/// <summary>Questions that several features ask.</summary>
public static class SchoolQueries
{
    public static Task<Guid?> CurrentTermId(this AppDbContext db, CancellationToken stop) =>
        db.Terms.Where(term => term.IsCurrent).Select(term => (Guid?)term.Id).SingleOrDefaultAsync(stop);

    /// <summary>The subjects a class does: the chosen ones, or every subject when none are chosen.</summary>
    public static IQueryable<Subject> SubjectsIn(this AppDbContext db, Guid classId) =>
        db.Subjects.Where(subject => !db.ClassSubjects.Any(row => row.ClassId == classId)
            || db.ClassSubjects.Any(row => row.ClassId == classId && row.SubjectId == subject.Id));

    /// <summary>The active pupils in a class for one term, in name order.</summary>
    public static IQueryable<Student> PupilsIn(this AppDbContext db, Guid classId, Guid termId) =>
        db.Enrolments
            .Where(row => row.ClassId == classId && row.TermId == termId && row.Student.Status == StudentStatus.Active)
            .Select(row => row.Student)
            .OrderBy(student => student.LastName).ThenBy(student => student.FirstName).ThenBy(student => student.Id);

    /// <summary>Adds an audit row. It is saved together with the change it describes.</summary>
    public static void Audit(this AppDbContext db, Guid userId, string action, string record, string? details = null) =>
        db.AuditLogs.Add(new AuditLog
        {
            UserId = userId, Action = action, Record = record,
            Details = details is { Length: > 4000 } ? details[..4000] : details
        });
}
