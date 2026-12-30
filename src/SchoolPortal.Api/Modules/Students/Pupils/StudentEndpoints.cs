using System.Linq.Expressions;
using System.Security.Cryptography;

namespace SchoolPortal.Api.Modules.Students;

public static class StudentEndpoints
{
    public static void MapStudents(this IEndpointRouteBuilder app)
    {
        var tagged = app.MapGroup("").WithTags("Pupils");
        tagged.MapPost("/classes/{classId:guid}/students", Add).RequireAuthorization(Policies.ClassTeacher)
            .WithSummary("Add a pupil to your own class");
        tagged.MapGet("/classes/{classId:guid}/students", InClass).RequireAuthorization(Policies.ClassViewer)
            .WithSummary("The pupils in a class this term");
        tagged.MapGet("/classes/{classId:guid}/unplaced-students", Unplaced).RequireAuthorization(Policies.ClassPlacer)
            .WithSummary("Pupils with no class this term, those who were in this class before first. Up to 200");
        tagged.MapGet("/students", Search).RequireAuthorization(Policies.Office)
            .WithSummary("Find pupils by name or admission number. Up to 50");
        tagged.MapGet("/students/{studentId:guid}", Get).RequireAuthorization(Policies.ChildViewer)
            .WithSummary("One pupil");
        tagged.MapPut("/students/{studentId:guid}", Update).RequireAuthorization(Policies.ChildClassTeacher)
            .WithSummary("Correct a pupil's details");
        tagged.MapPost("/students/{studentId:guid}/card-code", NewCard).RequireAuthorization(Policies.ChildCard)
            .WithSummary("Make a new ID card code. The old card stops working");
        tagged.MapPost("/students/{studentId:guid}/leave", Leave).RequireAuthorization(Policies.Head)
            .WithSummary("Mark that a pupil has left. Nothing is deleted");
        tagged.MapPost("/students/{studentId:guid}/return", Return).RequireAuthorization(Policies.Head)
            .WithSummary("Take back a pupil who left or finished, with a new card code. Then put them in a class");
        tagged.MapGet("/my-children", MyChildren).RequireAuthorization(Policies.Parent)
            .WithSummary("The children linked to you in this school");
    }

    private static async Task<Results<Ok<StudentResponse>, ProblemHttpResult>> Add(
        Guid classId, AddStudentRequest request, AppDbContext db, CancellationToken stop)
    {
        if (await db.CurrentTermId(stop) is not { } termId)
            return Problems.Conflict(Problems.NoCurrentTerm);
        if (await IsTaken(db, request.AdmissionNo, null, stop))
            return Problems.Conflict("This admission number is already used.");

        var student = new Student
        {
            AdmissionNo = request.AdmissionNo, FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(), DateOfBirth = request.DateOfBirth, Gender = request.Gender,
            CardCode = NewCardCode()
        };
        db.Students.Add(student);
        db.Enrolments.Add(new Enrolment { StudentId = student.Id, ClassId = classId, TermId = termId });
        await db.SaveChangesAsync(stop);
        return TypedResults.Ok(await db.Students.Where(row => row.Id == student.Id)
            .Select(ToResponse(true)).SingleAsync(stop));
    }

    private static async Task<Ok<List<StudentResponse>>> InClass(
        Guid classId, AppDbContext db, CancellationToken stop) =>
        TypedResults.Ok(await db.PupilsIn(classId, await db.CurrentTermId(stop) ?? Guid.Empty)
            .Select(ToResponse(true)).ToListAsync(stop));

    private static async Task<Results<Ok<List<UnplacedStudentResponse>>, NotFound>> Unplaced(
        Guid classId, AppDbContext db, CancellationToken stop, [StringLength(100)] string? search = null)
    {
        if (!await db.Classes.AnyAsync(row => row.Id == classId, stop))
            return TypedResults.NotFound();
        var words = search?.Trim().ToLower() ?? "";
        return TypedResults.Ok(await db.Students
            .Where(row => row.Status == StudentStatus.Active && !row.Enrolments.Any(place => place.Term.IsCurrent)
                && (row.FirstName + " " + row.LastName + " " + row.AdmissionNo).ToLower().Contains(words))
            .Select(row => new
            {
                Pupil = row,
                Last = row.Enrolments.OrderByDescending(place => place.Term.StartsOn)
                    .Select(place => new { place.ClassId, Name = place.Class.Name + (place.Class.Arm == "" ? "" : " " + place.Class.Arm) })
                    .FirstOrDefault()
            })
            .OrderByDescending(row => row.Last != null && row.Last.ClassId == classId)
            .ThenBy(row => row.Pupil.LastName).ThenBy(row => row.Pupil.FirstName).ThenBy(row => row.Pupil.Id).Take(200)
            .Select(row => new UnplacedStudentResponse(row.Pupil.Id, row.Pupil.AdmissionNo, row.Pupil.FirstName,
                row.Pupil.LastName, row.Last == null ? null : row.Last.Name, row.Last != null && row.Last.ClassId == classId))
            .ToListAsync(stop));
    }

    private static async Task<Ok<List<StudentResponse>>> Search(
        AppDbContext db, CancellationToken stop, [StringLength(100)] string? search = null)
    {
        var words = search?.Trim().ToLower() ?? "";
        return TypedResults.Ok(await db.Students
            .Where(row => (row.FirstName + " " + row.LastName + " " + row.AdmissionNo).ToLower().Contains(words))
            .OrderBy(row => row.LastName).ThenBy(row => row.FirstName).ThenBy(row => row.Id).Take(50)
            .Select(ToResponse(true)).ToListAsync(stop));
    }

    private static async Task<Results<Ok<StudentResponse>, NotFound>> Get(
        Guid studentId, AppDbContext db, SchoolAccess access, CancellationToken stop)
    {
        // A teacher can also be a parent, so ask whether they are staff for this child.
        var isStaff = await access.HasRole(SchoolAccess.Office) || await access.TeachesPupil(studentId);
        return await db.Students.Where(row => row.Id == studentId)
            .Select(ToResponse(isStaff)).SingleOrDefaultAsync(stop) is { } student
            ? TypedResults.Ok(student)
            : TypedResults.NotFound();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> Update(
        Guid studentId, UpdateStudentRequest request, AppDbContext db, CancellationToken stop)
    {
        if (await IsTaken(db, request.AdmissionNo, studentId, stop))
            return Problems.Conflict("This admission number is already used.");

        var student = await db.Students.SingleAsync(row => row.Id == studentId, stop);
        student.AdmissionNo = request.AdmissionNo;
        student.FirstName = request.FirstName.Trim();
        student.LastName = request.LastName.Trim();
        student.DateOfBirth = request.DateOfBirth;
        student.Gender = request.Gender;
        await db.SaveChangesAsync(stop);
        return TypedResults.NoContent();
    }

    private static async Task<Results<Ok<CardCodeResponse>, NotFound>> NewCard(
        Guid studentId, AppDbContext db, CancellationToken stop)
    {
        if (await db.Students.SingleOrDefaultAsync(row => row.Id == studentId, stop) is not { } student)
            return TypedResults.NotFound();
        student.CardCode = NewCardCode();
        await db.SaveChangesAsync(stop);
        return TypedResults.Ok(new CardCodeResponse(student.CardCode));
    }

    private static async Task<Results<NoContent, NotFound>> Leave(
        Guid studentId, AppDbContext db, CancellationToken stop)
    {
        if (await db.Students.SingleOrDefaultAsync(row => row.Id == studentId, stop) is not { } student)
            return TypedResults.NotFound();
        student.Status = StudentStatus.Left;
        student.CardCode = null;
        await db.SaveChangesAsync(stop);
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, NotFound>> Return(
        Guid studentId, AppDbContext db, CancellationToken stop)
    {
        if (await db.Students.SingleOrDefaultAsync(row => row.Id == studentId, stop) is not { } student)
            return TypedResults.NotFound();
        if (student.Status != StudentStatus.Active)
        {
            student.Status = StudentStatus.Active;
            student.CardCode = NewCardCode();
            await db.SaveChangesAsync(stop);
        }
        return TypedResults.NoContent();
    }

    private static async Task<Ok<List<StudentResponse>>> MyChildren(
        AppDbContext db, ICurrentUser currentUser, CancellationToken stop) =>
        TypedResults.Ok(await db.Students.Where(row => row.Parents.Any(link => link.ParentId == currentUser.Id))
            .OrderBy(row => row.FirstName).Select(ToResponse(false)).ToListAsync(stop));

    internal static string NewCardCode() => Convert.ToHexString(RandomNumberGenerator.GetBytes(16));

    private static Task<bool> IsTaken(AppDbContext db, string admissionNo, Guid? except, CancellationToken stop) =>
        db.Students.AnyAsync(row => row.AdmissionNo == admissionNo && row.Id != except, stop);

    private static Expression<Func<Student, StudentResponse>> ToResponse(bool forStaff) => student =>
        new StudentResponse(student.Id, student.AdmissionNo, student.FirstName, student.LastName,
            student.DateOfBirth, student.Gender, student.Status,
            student.Enrolments.Where(row => row.Term.IsCurrent).Select(row => (Guid?)row.ClassId).FirstOrDefault(),
            student.Enrolments.Where(row => row.Term.IsCurrent)
                .Select(row => row.Class.Name + (row.Class.Arm == "" ? "" : " " + row.Class.Arm)).FirstOrDefault(),
            forStaff ? student.CardCode : null);
}
