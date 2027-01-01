using System.Security.Cryptography;
using System.Text;

namespace SchoolPortal.Api.Modules.Students;

public sealed class UploadStudentsService(AppDbContext db, SchoolClock clock, ICurrentUser currentUser)
{
    public async Task<PreviewStudentsOutcome> Preview(Guid classId, byte[] file, CancellationToken stop)
    {
        if (await db.CurrentTermId(stop) is not { } termId)
            return new NoTerm();
        if (StudentWorkbook.Read(file, clock.Today) is not { } sheet)
            return new FileNotReadable();
        if (sheet.Rows is null)
            return new WrongPupilColumns();

        var rows = await CompareWithSchool(sheet.Rows, stop);
        int wrong = rows.Count(HasProblem), toAdd = rows.Count(IsNew);
        return new StudentUploadPreviewResponse(CodeFor(file, classId, termId), wrong == 0 && toAdd > 0, toAdd,
            rows.Count(row => row.AlreadyAdded), wrong, rows);
    }

    /// <summary>Saves every new pupil in the file, or none of them.</summary>
    public async Task<SaveStudentsOutcome> Save(
        Guid classId, byte[] file, string confirmCode, CancellationToken stop)
    {
        if (await db.CurrentTermId(stop) is not { } termId)
            return new NoTerm();
        if (confirmCode != CodeFor(file, classId, termId))
            return new NotThePreviewedFile();
        if (StudentWorkbook.Read(file, clock.Today) is not { } sheet)
            return new FileNotReadable();
        if (sheet.Rows is null)
            return new WrongPupilColumns();

        // Two saves at the same moment wait for each other, so the second one finds the pupils already there.
        await using var transaction = await db.Database.BeginTransactionAsync(stop);
        await db.Database.ExecuteSqlAsync($"""SELECT 1 FROM "Classes" WHERE "Id" = {classId} FOR UPDATE""", stop);

        // Checked again, because somebody can use an admission number after the preview.
        var rows = await CompareWithSchool(sheet.Rows, stop);
        if (rows.Any(HasProblem))
            return new RowsNeedFixing();
        var added = rows.Where(IsNew).ToList();
        if (added.Count == 0)
            return new NothingToSave();

        foreach (var row in added)
        {
            var student = new Student
            {
                AdmissionNo = row.AdmissionNo, FirstName = row.FirstName, LastName = row.LastName,
                DateOfBirth = row.DateOfBirth, Gender = row.Gender, CardCode = StudentEndpoints.NewCardCode()
            };
            db.Students.Add(student);
            db.Enrolments.Add(new Enrolment { StudentId = student.Id, ClassId = classId, TermId = termId });
        }
        db.Audit(currentUser.Id, "PupilsUploaded", $"Classes/{classId}", $"{added.Count} added");
        await db.SaveChangesAsync(stop);
        await transaction.CommitAsync(stop);
        return new StudentsSavedResponse(added.Count, rows.Count - added.Count);
    }

    /// <summary>
    /// The same number with the same name is a pupil who was added before. With another name, one of the two numbers
    /// is wrong, and only a person can tell which.
    /// </summary>
    private async Task<List<PupilRow>> CompareWithSchool(List<PupilRow> rows, CancellationToken stop)
    {
        var numbers = rows.Select(row => row.AdmissionNo.ToLowerInvariant()).ToList();
        var used = (await db.Students.Where(row => numbers.Contains(row.AdmissionNo.ToLower()))
                .Select(row => new { row.AdmissionNo, row.FirstName, row.LastName }).ToListAsync(stop))
            .ToLookup(row => row.AdmissionNo, StringComparer.OrdinalIgnoreCase);
        return rows.ConvertAll(row =>
            !used[row.AdmissionNo].Any() ? row
            : used[row.AdmissionNo].Any(pupil => Same(pupil.FirstName, row.FirstName) && Same(pupil.LastName, row.LastName))
                ? row with { AlreadyAdded = true }
                : row with { Problems = [.. row.Problems, PupilProblem.AdmissionNoUsedByAnother] });

        static bool Same(string one, string other) => one.Equals(other, StringComparison.OrdinalIgnoreCase);
    }

    private static bool HasProblem(PupilRow row) => row.Problems.Count > 0;

    private static bool IsNew(PupilRow row) => row is { AlreadyAdded: false, Problems.Count: 0 };

    private static string CodeFor(byte[] file, Guid classId, Guid termId) => Convert.ToHexString(
        SHA256.HashData([.. SHA256.HashData(file), .. Encoding.UTF8.GetBytes($"pupils|{classId}|{termId}")]));
}
