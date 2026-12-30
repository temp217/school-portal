namespace SchoolPortal.Api.Shared.Security;

/// <summary>
/// Who may do what. Everything is read from the database, not the token, so a removed person loses
/// access at once. The school filter limits every answer to the current school.
/// </summary>
public sealed class SchoolAccess(AppDbContext db, ICurrentUser currentUser)
{
    public static readonly SchoolRole[] Managers = [SchoolRole.Proprietor, SchoolRole.Head];
    public static readonly SchoolRole[] Office = [.. Managers, SchoolRole.Office];

    /// <summary>Those who change pupils and write to parents. The proprietor only looks.</summary>
    public static readonly SchoolRole[] Desk = [SchoolRole.Head, SchoolRole.Office];

    public static readonly SchoolRole[] Staff = [.. Office, SchoolRole.Teacher, SchoolRole.Gate];

    public async Task<bool> HasRole(params IEnumerable<SchoolRole> roles)
    {
        var userId = currentUser.UserId;
        return userId is not null && await db.SchoolMembers.AnyAsync(member => member.UserId == userId
            && roles.Contains(member.Role) && member.Status == MemberStatus.Active
            && member.School.Status == SchoolStatus.Active);
    }

    /// <summary>This term's class teacher. They handle every subject, so their row has no subject.</summary>
    public async Task<bool> IsClassTeacher(Guid classId) =>
        await HasRole(SchoolRole.Teacher) && await db.ClassTeachers.AnyAsync(row =>
            row.Term.IsCurrent && row.ClassId == classId && row.TeacherId == currentUser.UserId
            && row.SubjectId == null);

    /// <summary>The class teacher, or a teacher of any subject in the class, this term.</summary>
    public async Task<bool> TeachesIn(Guid classId) =>
        await HasRole(SchoolRole.Teacher) && await db.ClassTeachers.AnyAsync(row =>
            row.Term.IsCurrent && row.ClassId == classId && row.TeacherId == currentUser.UserId);

    /// <summary>The subjects this teacher may mark in the class. The class teacher may mark all that the class does.</summary>
    public async Task<List<Subject>> SubjectsToMark(Guid classId, CancellationToken stop)
    {
        var subjects = db.SubjectsIn(classId).OrderBy(subject => subject.Name);
        return await IsClassTeacher(classId)
            ? await subjects.ToListAsync(stop)
            : await subjects.Where(subject => db.ClassTeachers.Any(row => row.Term.IsCurrent && row.ClassId == classId
                && row.TeacherId == currentUser.UserId && row.SubjectId == subject.Id)).ToListAsync(stop);
    }

    public Task<Guid?> CurrentClassOf(Guid studentId) =>
        db.Enrolments.Where(row => row.StudentId == studentId && row.Term.IsCurrent)
            .Select(row => (Guid?)row.ClassId).SingleOrDefaultAsync();

    public async Task<bool> IsClassTeacherOf(Guid studentId) =>
        await CurrentClassOf(studentId) is { } classId && await IsClassTeacher(classId);

    public async Task<bool> TeachesPupil(Guid studentId) =>
        await CurrentClassOf(studentId) is { } classId && await TeachesIn(classId);

    public async Task<bool> IsParentOf(Guid studentId) =>
        await HasRole(SchoolRole.Parent) && await db.StudentParents.AnyAsync(link =>
            link.StudentId == studentId && link.ParentId == currentUser.UserId);
}
