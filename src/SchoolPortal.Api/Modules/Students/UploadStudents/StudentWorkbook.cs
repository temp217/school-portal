using System.Globalization;
using ClosedXML.Excel;

namespace SchoolPortal.Api.Modules.Students;

/// <summary>Reads and writes the Excel file of new pupils: one row for each pupil, on the first sheet.</summary>
public static class StudentWorkbook
{
    private const string AdmissionNo = "Admission number", FirstName = "First name", LastName = "Last name",
        GenderTitle = "Gender", DateOfBirth = "Date of birth";
    private static readonly string[] DateFormats = ["d/M/yyyy", "d-M-yyyy", "yyyy-M-d"];

    public static byte[] Template()
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Pupils");
        string[] titles = [$"{AdmissionNo} *", $"{FirstName} *", $"{LastName} *", $"{GenderTitle} (Female or Male)",
            $"{DateOfBirth} (day/month/year)"];
        foreach (var (index, title) in titles.Index())
        {
            // Text, so Excel keeps the zeros of 001 and does not swap the day and the month.
            sheet.Column(index + 1).Style.NumberFormat.SetFormat("@");
            sheet.Column(index + 1).Width = 30;
            sheet.Cell(1, index + 1).SetValue(title).Style.Font.SetBold();
        }
        sheet.Range(2, 4, ExcelFile.MaxRows, 4).CreateDataValidation().List("\"Female,Male\"", true);
        sheet.SheetView.FreezeRows(1);
        using var file = new MemoryStream();
        workbook.SaveAs(file);
        return file.ToArray();
    }

    /// <summary>
    /// Null when the file cannot be read. Rows is null when a needed column is missing. The columns can be in any
    /// order. It does not know which admission numbers the school uses already.
    /// </summary>
    public static StudentSheet? Read(byte[] file, DateOnly today) => ExcelFile.Read(file, workbook =>
    {
        var sheet = workbook.Worksheet(1);
        var titles = sheet.Row(1).CellsUsed().Select(cell => (Title: Title(cell), cell.Address.ColumnNumber))
            .ToLookup(row => row.Title, row => row.ColumnNumber, StringComparer.OrdinalIgnoreCase);
        string[] needed = [AdmissionNo, FirstName, LastName];
        if (needed.Any(title => titles[title].Count() != 1)
            || titles[GenderTitle].Count() > 1 || titles[DateOfBirth].Count() > 1)
            return new StudentSheet(null);

        var rows = new List<PupilRow>();
        for (var number = 2; number <= (sheet.LastRowUsed()?.RowNumber() ?? 1); number++)
        {
            IXLCell? Cell(string title) =>
                titles[title].Any() ? sheet.Cell(number, titles[title].First()) : null;
            string admissionNo = Text(Cell(AdmissionNo)), first = Text(Cell(FirstName)), last = Text(Cell(LastName)),
                genderText = Text(Cell(GenderTitle)), birthText = Text(Cell(DateOfBirth));
            if (admissionNo + first + last + genderText + birthText == "")
                continue;

            var gender = ReadGender(genderText);
            var birth = ReadDate(Cell(DateOfBirth), birthText);
            var problems = new List<PupilProblem>();
            void Check(bool isWrong, PupilProblem problem)
            {
                if (isWrong)
                    problems.Add(problem);
            }
            // The same limits as when one pupil is added.
            Check(admissionNo == "", PupilProblem.MissingAdmissionNo);
            Check(admissionNo.Length > 40, PupilProblem.AdmissionNoTooLong);
            Check(first == "", PupilProblem.MissingFirstName);
            Check(last == "", PupilProblem.MissingLastName);
            Check(first.Length > 200 || last.Length > 200, PupilProblem.NameTooLong);
            Check(genderText != "" && gender is null, PupilProblem.WrongGender);
            Check(birthText != "" && (birth is null || birth > today || birth < today.AddYears(-100)),
                PupilProblem.WrongDateOfBirth);
            rows.Add(new PupilRow(number, admissionNo, first, last, gender, birth, false, problems));
        }

        var repeated = rows.Where(row => row.AdmissionNo != "")
            .GroupBy(row => row.AdmissionNo, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1).Select(group => group.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return new StudentSheet([.. rows.Select(row => repeated.Contains(row.AdmissionNo)
            ? row with { Problems = [.. row.Problems, PupilProblem.RepeatedAdmissionNo] } : row)]);
    });

    /// <summary>The title without the star and the hint in brackets.</summary>
    private static string Title(IXLCell cell) => Text(cell).Split('(')[0].Trim(' ', '*');

    private static Gender? ReadGender(string text) => text.ToLowerInvariant() switch
    {
        "female" or "f" => Gender.Female,
        "male" or "m" => Gender.Male,
        _ => null
    };

    private static DateOnly? ReadDate(IXLCell? cell, string text) =>
        cell is null ? null
        : cell.Value.IsDateTime ? DateOnly.FromDateTime(cell.Value.GetDateTime())
        // A date pasted into a text column comes as Excel's own number for that day. A year, such as 2017, becomes a
        // day in 1905, which is refused as too long ago.
        : cell.Value.IsNumber && cell.Value.GetNumber() is > 0 and < 100_000 and var day
            ? DateOnly.FromDateTime(DateTime.FromOADate(day))
        : DateOnly.TryParseExact(text, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date : null;

    private static string Text(IXLCell? cell) => string.Join(' ',
        (cell?.GetString() ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}

public sealed record StudentSheet(List<PupilRow>? Rows);
