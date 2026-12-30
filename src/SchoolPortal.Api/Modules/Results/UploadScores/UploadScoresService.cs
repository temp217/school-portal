using System.Security.Cryptography;
using System.Text;

namespace SchoolPortal.Api.Modules.Results;

public sealed class UploadScoresService(
    AppDbContext db, SchoolAccess access, AlertWriter alerts, ClassResultsService results, GradingService grading,
    ICurrentUser currentUser)
{
    public async Task<PreviewScoresOutcome> Preview(
        Guid classId, byte[] file, string title, decimal maxScore, CancellationToken stop)
    {
        if (await db.CurrentTermId(stop) is not { } termId)
            return new NoTerm();
        var pupils = await db.PupilsIn(classId, termId).AsNoTracking().ToListAsync(stop);
        if (await Read(classId, termId, file, title, maxScore, pupils, stop) is not { } sheets)
            return new FileNotReadable();
        return PreviewOf(sheets.Sheets, null, pupils, CodeFor(file, title, maxScore));
    }

    private static ScorePreviewResponse PreviewOf(
        List<SheetPreview> sheets, NotesPreview? notes, List<Student> pupils, string code)
    {
        var names = ScoreWorkbook.NamesFor(pupils);
        var missing = sheets.Where(sheet => sheet.Problem is null).SelectMany(sheet => pupils
            .Where(pupil => sheet.Rows.All(row => row.StudentId != pupil.Id))
            .Select(pupil => new MissingPupil(sheet.SheetName, pupil.Id, names[pupil.Id])));
        return new ScorePreviewResponse(code, Good(sheets).Count(),
            Skipped(sheets) + Skipped(notes), sheets, [.. missing], notes);
    }

    public async Task<SaveScoresOutcome> Save(
        Guid classId, byte[] file, string fileName, string title, decimal maxScore, string confirmCode,
        CancellationToken stop)
    {
        if (confirmCode != CodeFor(file, title, maxScore))
            return new NotThePreviewedFile();
        if (await db.CurrentTermId(stop) is not { } termId)
            return new NoTerm();
        var pupils = await db.PupilsIn(classId, termId).AsNoTracking().ToListAsync(stop);
        if (await Read(classId, termId, file, title, maxScore, pupils, stop) is not { Sheets: var sheets })
            return new FileNotReadable();
        if (!Good(sheets).Any())
            return new NothingToSave();

        var upload = new ScoreUpload
        {
            FileName = fileName.Length > 200 ? fileName[^200..] : fileName, ClassId = classId, TermId = termId,
            UploadedById = currentUser.Id, SheetCount = sheets.Count,
            RowsSent = Good(sheets).Count(), RowsSkipped = Skipped(sheets)
        };
        db.ScoreUploads.Add(upload);

        var lines = new Dictionary<Guid, List<string>>();
        foreach (var group in Good(sheets).GroupBy(item => item.Sheet))
        {
            var test = new SubjectTest
            {
                ClassId = classId, TermId = termId, SubjectId = group.Key.SubjectId!.Value, Title = title,
                MaxScore = maxScore, ScoreUploadId = upload.Id
            };
            db.Tests.Add(test);
            foreach (var (_, row) in group)
            {
                var studentId = row.StudentId!.Value;
                db.TestScores.Add(new TestScore
                {
                    TestId = test.Id, StudentId = studentId, Score = row.Score!.Value, Comment = row.Comment
                });
                if (!lines.TryGetValue(studentId, out var subjects))
                    lines[studentId] = subjects = [];
                subjects.Add($"{group.Key.SheetName.Trim()} {row.Score:0.##}/{maxScore:0.##}");
            }
        }

        // One alert for each child, however many subjects are in the file.
        await alerts.AddForChildren(lines.Keys, AlertType.Score, $"Scores: {title}",
            id => $"{pupils.Single(pupil => pupil.Id == id).FirstName}: {string.Join(", ", lines[id])}", stop);
        db.Audit(currentUser.Id, "ScoresUploaded", $"ScoreUploads/{upload.Id}",
            $"{title}, {upload.RowsSent} saved, {upload.RowsSkipped} skipped");
        await db.SaveChangesAsync(stop);
        return new ScoresSaved(new ScoresSavedResponse(upload.Id, upload.RowsSent, upload.RowsSkipped));
    }

    public async Task<PreviewScoresOutcome> PreviewExam(Guid classId, byte[] file, CancellationToken stop)
    {
        if (await db.CurrentTermId(stop) is not { } termId)
            return new NoTerm();
        var pupils = await db.PupilsIn(classId, termId).AsNoTracking().ToListAsync(stop);
        var highest = (await grading.Get(stop)).ExamPart;
        if (await ReadExam(classId, file, highest, pupils, stop) is not { } sheets)
            return new FileNotReadable();
        return PreviewOf(sheets.Sheets, sheets.Notes, pupils, CodeFor(file, ExamTitle, highest));
    }

    /// <summary>Parents get no alert, because they see exam scores only when the head releases the results.</summary>
    public async Task<SaveExamFileOutcome> SaveExam(
        Guid classId, byte[] file, string confirmCode, CancellationToken stop)
    {
        // The highest score is part of the code, so a file previewed before the split changed is not saved.
        var highest = (await grading.Get(stop)).ExamPart;
        if (confirmCode != CodeFor(file, ExamTitle, highest))
            return new NotThePreviewedFile();
        if (await db.CurrentTermId(stop) is not { } termId)
            return new NoTerm();
        var pupils = await db.PupilsIn(classId, termId).AsNoTracking().ToListAsync(stop);
        if (await ReadExam(classId, file, highest, pupils, stop) is not { Sheets: var sheets, Notes: var sheet })
            return new FileNotReadable();
        var scores = Good(sheets).Select(item =>
            new ExamScore(item.Sheet.SubjectId!.Value, item.Row.StudentId!.Value, item.Row.Score!.Value)).ToList();
        var notes = (sheet?.Rows ?? []).Where(row => row.Problem is null)
            .Select(row => new PupilNote(row.StudentId!.Value, row.Ratings, row.Comment)).ToList();
        if (scores.Count == 0 && notes.Count == 0)
            return new NothingToSave();

        return await results.SetExamScores(classId, termId, scores, currentUser.Id, stop, notes) switch
        {
            ExamScoresSet => new ExamFileSavedResponse(scores.Count, Skipped(sheets) + Skipped(sheet), notes.Count),
            PupilNotInClass problem => problem,
            ResultsLocked problem => problem,
            ScoreAboveMaximum problem => problem,
        };
    }

    private const string ExamTitle = "Exam";

    private async Task<WorkbookPreview?> ReadExam(
        Guid classId, byte[] file, decimal highest, List<Student> pupils, CancellationToken stop)
    {
        var all = await db.Subjects.AsNoTracking().ToListAsync(stop);
        var allowed = (await access.SubjectsToMark(classId, stop)).Select(subject => subject.Id).ToHashSet();
        return ScoreWorkbook.Read(file, highest, pupils, all, allowed, new HashSet<Guid>(), isExam: true,
            mayNote: await access.IsClassTeacher(classId));
    }

    private async Task<WorkbookPreview?> Read(
        Guid classId, Guid termId, byte[] file, string title, decimal maxScore, List<Student> pupils,
        CancellationToken stop)
    {
        var all = await db.Subjects.AsNoTracking().ToListAsync(stop);
        var allowed = (await access.SubjectsToMark(classId, stop)).Select(subject => subject.Id).ToHashSet();
        var saved = await db.Tests
            .Where(test => test.ClassId == classId && test.TermId == termId && test.Title == title)
            .Select(test => test.SubjectId).ToListAsync(stop);
        return ScoreWorkbook.Read(file, maxScore, pupils, all, allowed, saved.ToHashSet());
    }

    private static IEnumerable<(SheetPreview Sheet, RowPreview Row)> Good(List<SheetPreview> sheets) =>
        from sheet in sheets where sheet.Problem is null
        from row in sheet.Rows where row.Problem is null
        select (sheet, row);

    private static int Skipped(List<SheetPreview> sheets) =>
        sheets.Sum(sheet => sheet.Rows.Count(row => row.Problem is not null));

    private static int Skipped(NotesPreview? notes) => notes?.Rows.Count(row => row.Problem is not null) ?? 0;

    private static string CodeFor(byte[] file, string title, decimal maxScore) => Convert.ToHexString(
        SHA256.HashData([.. SHA256.HashData(file), .. Encoding.UTF8.GetBytes($"{maxScore:0.00}|{title}")]));
}
