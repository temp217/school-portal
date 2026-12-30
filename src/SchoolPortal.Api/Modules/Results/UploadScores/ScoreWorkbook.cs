using System.IO.Compression;
using ClosedXML.Excel;

namespace SchoolPortal.Api.Modules.Results;

/// <summary>Reads and writes the Excel file: one sheet per subject, with Name, Score and Comment. For an exam: Name,
/// the test scores so far to look at, and Exam score. The class teacher's exam file also has a sheet for comments and
/// behaviour.</summary>
public static class ScoreWorkbook
{
    public const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    public const int MaxFileBytes = 2 * 1024 * 1024;
    private const long MaxUnpackedBytes = 50 * 1024 * 1024;
    private const int MaxSheets = 40;
    private const int MaxRows = 1000;
    private static readonly string[] TestColumns = ["Name", "Score", "Comment"];

    // Another title for the score, so a file of test scores cannot be saved as the exam by mistake.
    private const string ExamColumn = "Exam score";

    public const string NotesSheet = "Comments and behaviour";
    private const string CommentColumn = "Class teacher's comment";
    private const int MaxNote = 1000;
    private static readonly string[] NoteColumns =
        ["Name", .. TermBehaviour.Traits.Select(trait => $"{trait} (1 to 5)"), CommentColumn];

    /// <summary>Two pupils can share a name. Then the admission number is added to tell them apart.</summary>
    public static Dictionary<Guid, string> NamesFor(IReadOnlyList<Student> pupils)
    {
        var repeated = pupils.GroupBy(FullName, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1).Select(group => group.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return pupils.ToDictionary(pupil => pupil.Id, pupil => repeated.Contains(FullName(pupil))
            ? $"{FullName(pupil)} ({pupil.AdmissionNo})" : FullName(pupil));
    }

    public static byte[] Template(IReadOnlyList<Subject> subjects, IReadOnlyList<Student> pupils)
    {
        var names = NamesFor(pupils);
        using var workbook = new XLWorkbook();
        foreach (var subject in subjects)
        {
            var sheet = workbook.AddWorksheet(subject.Name);
            for (var column = 0; column < TestColumns.Length; column++)
                sheet.Cell(1, column + 1).SetValue(TestColumns[column]).Style.Font.SetBold();
            for (var index = 0; index < pupils.Count; index++)
                sheet.Cell(index + 2, 1).SetValue(names[pupils[index].Id]);
            sheet.Column(1).Width = 35;
            sheet.Column(2).Width = 12;
            sheet.Column(3).Width = 40;
            sheet.SheetView.FreezeRows(1);
        }
        using var file = new MemoryStream();
        workbook.SaveAs(file);
        return file.ToArray();
    }

    /// <summary>
    /// The test scores are there to look at. Only the last column, Exam score, is read when the file comes back.
    /// Notes are the results so far, for the class teacher. Null leaves out the sheet for comments.
    /// </summary>
    public static byte[] ExamTemplate(
        IReadOnlyList<Subject> subjects, IReadOnlyList<Student> pupils, IReadOnlyList<SubjectTest> tests,
        GradeScale scale, IReadOnlyList<TermResult>? notes)
    {
        var names = NamesFor(pupils);
        using var workbook = new XLWorkbook();
        foreach (var subject in subjects)
        {
            var sheet = workbook.AddWorksheet(subject.Name);
            var mine = tests.Where(test => test.SubjectId == subject.Id).OrderBy(test => test.CreatedAt).ToList();
            string[] titles = mine.Count == 0 ? ["Name", ExamColumn] : ["Name",
                .. mine.Select(test => $"{test.Title} (out of {test.MaxScore:0.##})"),
                $"Tests (out of {scale.TestPart})", ExamColumn];
            for (var column = 0; column < titles.Length; column++)
            {
                sheet.Cell(1, column + 1).SetValue(titles[column]).Style.Font.SetBold().Alignment.SetWrapText();
                sheet.Column(column + 1).Width = column == 0 ? 35 : 14;
            }

            for (var index = 0; index < pupils.Count; index++)
            {
                var row = index + 2;
                sheet.Cell(row, 1).SetValue(names[pupils[index].Id]);
                var done = new List<(decimal, decimal)>();
                for (var column = 0; column < mine.Count; column++)
                    if (mine[column].Scores.Find(entry => entry.StudentId == pupils[index].Id) is { } score)
                    {
                        sheet.Cell(row, column + 2).SetValue(score.Score);
                        done.Add((score.Score, mine[column].MaxScore));
                    }
                // An empty box, not zero, for a child who has no test score.
                if (done.Count > 0)
                    sheet.Cell(row, mine.Count + 2).SetValue(scale.TestTotal(done));
            }
            // Grey says that these are not for typing in.
            if (mine.Count > 0)
                sheet.Range(1, 2, pupils.Count + 1, mine.Count + 2).Style.Fill.SetBackgroundColor(XLColor.FromHtml("#E7EAE9"));
            sheet.SheetView.Freeze(1, 1);
        }
        if (notes is not null)
            AddNotes(workbook.AddWorksheet(NotesSheet), pupils, names, notes);
        using var file = new MemoryStream();
        workbook.SaveAs(file);
        return file.ToArray();
    }

    private static void AddNotes(IXLWorksheet sheet, IReadOnlyList<Student> pupils,
        Dictionary<Guid, string> names, IReadOnlyList<TermResult> notes)
    {
        for (var column = 0; column < NoteColumns.Length; column++)
        {
            sheet.Cell(1, column + 1).SetValue(NoteColumns[column]).Style.Font.SetBold().Alignment.SetWrapText();
            sheet.Column(column + 1).Width = column == 0 ? 35 : column == NoteColumns.Length - 1 ? 70 : 14;
        }
        for (var index = 0; index < pupils.Count; index++)
        {
            sheet.Cell(index + 2, 1).SetValue(names[pupils[index].Id]);
            if (notes.FirstOrDefault(row => row.StudentId == pupils[index].Id) is not { } saved)
                continue;
            foreach (var entry in saved.Behaviour)
                if (TermBehaviour.Traits.Index().FirstOrDefault(row => row.Item == entry.Trait) is { Item: not null } trait)
                    sheet.Cell(index + 2, trait.Index + 2).SetValue(entry.Rating);
            sheet.Cell(index + 2, NoteColumns.Length).SetValue(saved.TeacherComment ?? "");
        }
        sheet.SheetView.Freeze(1, 1);
    }

    /// <summary>Null when the file is not an Excel file we can read, or is too big.</summary>
    public static WorkbookPreview? Read(
        byte[] file, decimal maxScore, IReadOnlyList<Student> pupils, IReadOnlyList<Subject> allSubjects,
        IReadOnlySet<Guid> allowedSubjects, IReadOnlySet<Guid> alreadySaved, bool isExam = false,
        bool mayNote = false)
    {
        try
        {
            // A small file can unpack into a huge one, so look before opening it.
            using (var zip = new ZipArchive(new MemoryStream(file)))
                if (zip.Entries.Sum(entry => entry.Length) > MaxUnpackedBytes)
                    return null;

            using var workbook = new XLWorkbook(new MemoryStream(file));
            if (workbook.Worksheets.Count > MaxSheets
                || workbook.Worksheets.Any(sheet => (sheet.LastRowUsed()?.RowNumber() ?? 0) > MaxRows))
                return null;

            var idsByName = NamesFor(pupils).ToDictionary(
                pair => pair.Value, pair => pair.Key, StringComparer.OrdinalIgnoreCase);
            var seen = new HashSet<Guid>();
            bool IsNotes(IXLWorksheet sheet) =>
                isExam && sheet.Name.Trim().Equals(NotesSheet, StringComparison.OrdinalIgnoreCase);
            return new WorkbookPreview([.. workbook.Worksheets.Where(sheet => !IsNotes(sheet)).Select(ReadSheet)],
                workbook.Worksheets.FirstOrDefault(IsNotes) is not { } notes ? null
                : mayNote ? ReadNotes(notes, idsByName) : new NotesPreview(SheetProblem.NotYourSubject, []));

            SheetPreview ReadSheet(IXLWorksheet sheet)
            {
                var subject = allSubjects.FirstOrDefault(
                    item => item.Name.Equals(sheet.Name.Trim(), StringComparison.OrdinalIgnoreCase));
                SheetProblem? problem =
                    subject is null ? SheetProblem.UnknownSubject
                    : !allowedSubjects.Contains(subject.Id) ? SheetProblem.NotYourSubject
                    : alreadySaved.Contains(subject.Id) ? SheetProblem.AlreadySaved
                    : !seen.Add(subject.Id) ? SheetProblem.RepeatedSubject
                    : ScoreColumn(sheet, isExam) is null ? SheetProblem.WrongColumns
                    : null;
                return problem is null
                    ? new SheetPreview(sheet.Name, subject!.Id, null, ReadRows(sheet, maxScore, idsByName, ScoreColumn(sheet, isExam)!.Value, isExam))
                    : new SheetPreview(sheet.Name, subject?.Id, problem, []);
            }
        }
        // The file comes from a person, and a damaged one makes the library throw many kinds of error.
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>Which column has the scores, or null when this is not the right template.</summary>
    private static int? ScoreColumn(IXLWorksheet sheet, bool isExam)
    {
        bool Has(int column, string title) =>
            Text(sheet.Cell(1, column)).Equals(title, StringComparison.OrdinalIgnoreCase);
        if (!isExam)
            return TestColumns.Index().All(column => Has(column.Index + 1, column.Item)) ? 2 : null;

        // The tests come first, and each class has its own number of them.
        var found = Enumerable.Range(2, Math.Clamp(sheet.LastColumnUsed()?.ColumnNumber() ?? 1, 1, 200))
            .Where(column => Has(column, ExamColumn)).ToList();
        return Has(1, TestColumns[0]) && found.Count == 1 ? found[0] : null;
    }

    private static List<RowPreview> ReadRows(
        IXLWorksheet sheet, decimal maxScore, Dictionary<string, Guid> idsByName, int scoreColumn, bool isExam)
    {
        var rows = new List<RowPreview>();
        for (var number = 2; number <= (sheet.LastRowUsed()?.RowNumber() ?? 1); number++)
        {
            var name = string.Join(' ', Text(sheet.Cell(number, 1)).Split(' ', StringSplitOptions.RemoveEmptyEntries));
            var scoreText = Text(sheet.Cell(number, scoreColumn));
            var comment = isExam ? "" : Text(sheet.Cell(number, 3));
            if (name == "" && scoreText == "" && comment == "")
                continue;

            Guid? studentId = idsByName.TryGetValue(name, out var id) ? id : null;
            decimal? score = sheet.Cell(number, scoreColumn).TryGetValue<decimal>(out var value) && scoreText != ""
                ? Math.Round(value, 2, MidpointRounding.AwayFromZero) : null;
            RowProblem? problem =
                studentId is null ? RowProblem.UnknownName
                : scoreText == "" ? RowProblem.MissingScore
                : score is null ? RowProblem.NotANumber
                : score < 0 ? RowProblem.BelowZero
                : score > maxScore ? RowProblem.AboveMaximum
                : comment.Length > 500 ? RowProblem.CommentTooLong
                : null;
            rows.Add(new RowPreview(number, name, studentId, score, comment == "" ? null : comment, problem));
        }

        // We cannot know which of the two is right, so neither is saved.
        var repeated = rows.Where(row => row.StudentId is not null).GroupBy(row => row.StudentId)
            .Where(group => group.Count() > 1).Select(group => group.Key).ToHashSet();
        return [.. rows.Select(row => row.StudentId is not null && repeated.Contains(row.StudentId)
            ? row with { Problem = RowProblem.RepeatedName } : row)];
    }

    private static NotesPreview ReadNotes(IXLWorksheet sheet, Dictionary<string, Guid> idsByName)
    {
        if (!NoteColumns.Index().All(column =>
            Text(sheet.Cell(1, column.Index + 1)).Equals(column.Item, StringComparison.OrdinalIgnoreCase)))
            return new NotesPreview(SheetProblem.WrongColumns, []);

        var rows = new List<NotePreview>();
        for (var number = 2; number <= (sheet.LastRowUsed()?.RowNumber() ?? 1); number++)
        {
            var name = string.Join(' ', Text(sheet.Cell(number, 1)).Split(' ', StringSplitOptions.RemoveEmptyEntries));
            var comment = Text(sheet.Cell(number, NoteColumns.Length));
            var typed = TermBehaviour.Traits.Index()
                .Select(row => (Trait: row.Item, Cell: sheet.Cell(number, row.Index + 2)))
                .Where(row => Text(row.Cell) != "").ToList();
            // Nothing was written about this pupil, which is not a mistake.
            if (comment == "" && typed.Count == 0)
                continue;

            var ratings = typed.Where(row => row.Cell.TryGetValue<decimal>(out var value) && value is 1 or 2 or 3 or 4 or 5)
                .Select(row => new BehaviourResponse(row.Trait, (int)row.Cell.GetValue<decimal>())).ToList();
            Guid? studentId = idsByName.TryGetValue(name, out var id) ? id : null;
            RowProblem? problem =
                studentId is null ? RowProblem.UnknownName
                : ratings.Count != typed.Count ? RowProblem.WrongRating
                : comment.Length > MaxNote ? RowProblem.CommentTooLong
                : null;
            rows.Add(new NotePreview(number, name, studentId, ratings, comment == "" ? null : comment, problem));
        }
        var repeated = rows.Where(row => row.StudentId is not null).GroupBy(row => row.StudentId)
            .Where(group => group.Count() > 1).Select(group => group.Key).ToHashSet();
        return new NotesPreview(null, [.. rows.Select(row => row.StudentId is not null && repeated.Contains(row.StudentId)
            ? row with { Problem = RowProblem.RepeatedName } : row)]);
    }

    private static string FullName(Student pupil) => string.Join(' ',
        $"{pupil.FirstName} {pupil.LastName}".Split(' ', StringSplitOptions.RemoveEmptyEntries));

    private static string Text(IXLCell cell) => cell.GetString().Trim();
}

/// <summary>What is in a file. Notes is null when it has no sheet for comments and behaviour.</summary>
public sealed record WorkbookPreview(List<SheetPreview> Sheets, NotesPreview? Notes);
