using System.IO.Compression;
using ClosedXML.Excel;

namespace SchoolPortal.Api.Modules.Results;

/// <summary>Reads and writes the Excel file: one sheet per subject, with Name, Score and Comment. For an exam: Name,
/// the test scores so far to look at, and Exam score.</summary>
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
    /// </summary>
    public static byte[] ExamTemplate(
        IReadOnlyList<Subject> subjects, IReadOnlyList<Student> pupils, IReadOnlyList<SubjectTest> tests)
    {
        var names = NamesFor(pupils);
        using var workbook = new XLWorkbook();
        foreach (var subject in subjects)
        {
            var sheet = workbook.AddWorksheet(subject.Name);
            var mine = tests.Where(test => test.SubjectId == subject.Id).OrderBy(test => test.CreatedAt).ToList();
            string[] titles = mine.Count == 0 ? ["Name", ExamColumn] : ["Name",
                .. mine.Select(test => $"{test.Title} (out of {test.MaxScore:0.##})"),
                $"Tests (out of {GradeScale.TestPart:0})", ExamColumn];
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
                    sheet.Cell(row, mine.Count + 2).SetValue(GradeScale.TestTotal(done));
            }
            // Grey says that these are not for typing in.
            if (mine.Count > 0)
                sheet.Range(1, 2, pupils.Count + 1, mine.Count + 2).Style.Fill.SetBackgroundColor(XLColor.FromHtml("#E7EAE9"));
            sheet.SheetView.Freeze(1, 1);
        }
        using var file = new MemoryStream();
        workbook.SaveAs(file);
        return file.ToArray();
    }

    /// <summary>Null when the file is not an Excel file we can read, or is too big.</summary>
    public static List<SheetPreview>? Read(
        byte[] file, decimal maxScore, IReadOnlyList<Student> pupils, IReadOnlyList<Subject> allSubjects,
        IReadOnlySet<Guid> allowedSubjects, IReadOnlySet<Guid> alreadySaved, bool isExam = false)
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
            return [.. workbook.Worksheets.Select(sheet => ReadSheet(sheet))];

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

    private static string FullName(Student pupil) => string.Join(' ',
        $"{pupil.FirstName} {pupil.LastName}".Split(' ', StringSplitOptions.RemoveEmptyEntries));

    private static string Text(IXLCell cell) => cell.GetString().Trim();
}
