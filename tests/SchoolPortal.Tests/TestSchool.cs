using SchoolPortal.Api.Modules.Identity;
using SchoolPortal.Api.Modules.Schools;
using SchoolPortal.Api.Modules.Students;

namespace SchoolPortal.Tests;

/// <summary>A new school with two classes. Each class has its own teacher and one pupil.</summary>
public sealed class TestSchool
{
    private static int lastPhone;

    public Guid Id { get; private init; }
    public Guid TeacherId { get; private init; }
    public Guid OtherTeacherId { get; private init; }
    public Guid SubjectTeacherId { get; private init; }
    public Guid ParentId { get; private init; }
    public Guid PupilId { get; private init; }
    public Guid OtherClassPupilId { get; private init; }

    public static string NewPhone() => $"+234{Interlocked.Increment(ref lastPhone):0000000000}";

    public static async Task<TestSchool> Create(ApiFixture api, CancellationToken stop)
    {
        await using var db = api.OpenDatabase(null);

        User NewUser(string name) => db.Users.Add(new User { FullName = name, Phone = NewPhone() }).Entity;
        User owner = NewUser("Owner"), teacher = NewUser("Teacher"), otherTeacher = NewUser("Other Teacher"),
            subjectTeacher = NewUser("Subject Teacher"), parent = NewUser("Parent");

        var school = db.Schools.Add(new School
        {
            Name = "School", JoinCode = Guid.NewGuid().ToString("N")[..12], Proprietor = owner
        }).Entity;
        var term = db.Terms.Add(new Term
        {
            School = school, Session = "2026/2027", Name = TermName.First, IsCurrent = true,
            StartsOn = new DateOnly(2026, 9, 14), EndsOn = new DateOnly(2026, 12, 18)
        }).Entity;
        var maths = db.Subjects.Add(new Subject { School = school, Name = "Maths" }).Entity;

        void AddMember(User user, SchoolRole role) => db.SchoolMembers.Add(new SchoolMember
        {
            School = school, User = user, Role = role, Status = MemberStatus.Active
        });
        AddMember(teacher, SchoolRole.Teacher);
        AddMember(otherTeacher, SchoolRole.Teacher);
        AddMember(subjectTeacher, SchoolRole.Teacher);
        AddMember(parent, SchoolRole.Parent);

        Student AddClass(string arm, User classTeacher)
        {
            var schoolClass = new SchoolClass { School = school, Name = "Primary 5", Arm = arm };
            var pupil = new Student { School = school, AdmissionNo = arm, FirstName = "Ada", LastName = arm };
            db.ClassTeachers.Add(new ClassTeacher { School = school, Class = schoolClass, Teacher = classTeacher });
            db.Enrolments.Add(new Enrolment { School = school, Class = schoolClass, Student = pupil, Term = term });
            return pupil;
        }
        var firstPupil = AddClass("A", teacher);
        var secondPupil = AddClass("B", otherTeacher);
        db.ClassTeachers.Add(new ClassTeacher
        {
            School = school, Class = db.Classes.Local.Single(row => row.Arm == "A"),
            Teacher = subjectTeacher, Subject = maths
        });

        await db.SaveChangesAsync(stop);
        return new TestSchool
        {
            Id = school.Id, TeacherId = teacher.Id, OtherTeacherId = otherTeacher.Id,
            SubjectTeacherId = subjectTeacher.Id, ParentId = parent.Id,
            PupilId = firstPupil.Id, OtherClassPupilId = secondPupil.Id
        };
    }
}
