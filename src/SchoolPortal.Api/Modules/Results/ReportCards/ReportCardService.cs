using System.Globalization;

namespace SchoolPortal.Api.Modules.Results;

/// <summary>Fills in a school's report card for one pupil and one term.</summary>
public sealed class ReportCardService(AppDbContext db, ICurrentSchool current, IFileStore files,
    ILogger<ReportCardService> log)
{
    private const string UsualColour = "#143a31";
    private static readonly Lazy<string> SampleFile = new(() =>
    {
        using var stream = typeof(ReportCardService).Assembly.GetManifestResourceStream("SampleReportCard.html")!;
        return new StreamReader(stream).ReadToEnd();
    });

    public static string Sample => SampleFile.Value;

    /// <summary>Null when there is no result, or it is still a draft that this person may not see.</summary>
    public async Task<ReportCardResponse?> For(Guid studentId, Guid termId, bool seesDrafts, CancellationToken stop)
    {
        var result = await db.TermResults.AsNoTracking().AsSplitQuery()
            .Include(row => row.Student).Include(row => row.Term).Include(row => row.Behaviour)
            .Include(row => row.Lines).ThenInclude(line => line.Subject)
            .SingleOrDefaultAsync(row => row.StudentId == studentId && row.TermId == termId
                && (seesDrafts || row.ReleasedAt != null), stop);
        if (result is null)
            return null;

        var place = await db.Enrolments.Where(row => row.StudentId == studentId && row.TermId == termId)
            .Select(row => new
            {
                Name = row.Class.Name + (row.Class.Arm == "" ? "" : " " + row.Class.Arm),
                Teacher = row.Class.Teachers.Where(teacher => teacher.TermId == termId && teacher.SubjectId == null)
                    .Select(teacher => teacher.Teacher.FullName).FirstOrDefault()
            }).SingleOrDefaultAsync(stop);
        var days = await db.Attendance.Where(row => row.StudentId == studentId
                && row.Date >= result.Term.StartsOn && row.Date <= result.Term.EndsOn
                && db.RegisterConfirmations.Any(done => done.ClassId == row.ClassId && done.Date == row.Date))
            .GroupBy(row => row.Status).Select(group => new { group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.Key, row => row.Count, stop);
        var next = await db.Terms.Where(row => row.StartsOn > result.Term.StartsOn).OrderBy(row => row.StartsOn)
            .Select(row => (DateOnly?)row.StartsOn).FirstOrDefaultAsync(stop);

        var name = $"{result.Student.FirstName} {result.Student.LastName}";
        var html = await Fill(new Card(name, result.Student.AdmissionNo, place?.Name ?? "", place?.Teacher ?? "",
            result.Term.Session, result.Term.Name.ToString(), result.TestPart, result.Average,
            days.GetValueOrDefault(AttendanceStatus.Present), days.GetValueOrDefault(AttendanceStatus.Late),
            days.GetValueOrDefault(AttendanceStatus.Absent), result.TeacherComment, result.HeadComment, next,
            [.. result.Lines.OrderBy(line => line.Subject.Name)
                .Select(line => new CardLine(line.Subject.Name, line.TestTotal, line.ExamScore, line.Grade))],
            result.Behaviour.ToDictionary(row => row.Trait, row => row.Rating)), result.ReleasedAt is null, stop);
        return new ReportCardResponse($"{name} {result.Term.Name} term {result.Term.Session}".Replace('/', '-'), html);
    }

    /// <summary>The report card of a pupil who does not exist, to check how the template looks.</summary>
    public async Task<ReportCardResponse> Example(CancellationToken stop)
    {
        var names = await db.Subjects.OrderBy(row => row.Name).Take(12).Select(row => row.Name).ToListAsync(stop);
        var scale = GradeScale.Default;
        var lines = (names.Count > 0 ? names : ["English", "Maths", "Science"]).Select((subject, index) =>
        {
            decimal tests = 24 + index * 5 % 15, exam = 35 + index * 7 % 24;
            return new CardLine(subject, tests, exam, scale.For(tests + exam));
        }).ToList();
        return new ReportCardResponse("Example report card", await Fill(new Card("Ada Example", "0001", "Primary 5 A",
            "Mrs Teacher", "2026/2027", "First", scale.TestPart, Math.Round(lines.Average(line => line.Tests + line.Exam!.Value), 2),
            58, 3, 2, "A hard-working pupil who asks good questions.", "Well done. Keep it up.", new DateOnly(2027, 1, 11), lines,
            TermBehaviour.Traits.Select((trait, index) => (trait, Rating: 5 - index % 3)).ToDictionary(row => row.trait, row => row.Rating)),
            false, stop));
    }

    private async Task<string> Fill(Card card, bool isDraft, CancellationToken stop)
    {
        // Schools has no school filter, so the id must come from the login.
        var school = await db.Schools.AsNoTracking().SingleAsync(row => row.Id == current.SchoolId, stop);
        var template = await db.ReportTemplates.Select(row => row.Html).SingleOrDefaultAsync(stop) ?? Sample;
        var single = Row(
            ("SchoolName", school.Name), ("SchoolAddress", school.Address ?? ""),
            ("SchoolLogo", await Logo(school.LogoKey, stop)),
            ("MainColour", school.Theme?.Primary ?? UsualColour),
            ("StudentName", card.Name), ("AdmissionNo", card.AdmissionNo), ("Class", card.Class),
            ("ClassTeacher", card.Teacher), ("Session", card.Session), ("Term", card.Term),
            ("TestPart", $"{card.TestPart}"), ("ExamPart", $"{100 - card.TestPart}"), ("Average", Number(card.Average)),
            ("DaysOpen", $"{card.OnTime + card.Late + card.Absent}"), ("DaysPresent", $"{card.OnTime + card.Late}"),
            ("DaysLate", $"{card.Late}"), ("DaysAbsent", $"{card.Absent}"),
            ("TeacherComment", card.TeacherComment ?? ""), ("HeadComment", card.HeadComment ?? ""),
            ("NextTermBegins", card.NextTerm?.ToString("d MMMM yyyy", CultureInfo.InvariantCulture) ?? "To be announced"));
        return ReportFiller.Fill(template, new ReportValues(single,
            [.. card.Lines.Select(line => Row(("Subject", line.Subject), ("Tests", Number(line.Tests)), ("Exam", Number(line.Exam)),
                ("Total", Number(line.Tests + line.Exam)), ("Grade", line.Grade == "" ? "-" : line.Grade)))],
            [.. TermBehaviour.Traits.Select(trait => Row(("Trait", trait),
                ("Rating", card.Behaviour.TryGetValue(trait, out var rating) ? $"{rating}" : "-")))]), isDraft);
    }

    /// <summary>The logo inside the page, because an iPhone makes the PDF before a picture from a link has loaded.</summary>
    private async Task<string> Logo(string? key, CancellationToken stop)
    {
        if (key is null)
            return "";
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop);
        limit.CancelAfter(TimeSpan.FromSeconds(10));
        try
        {
            return await files.ReadPublic(key, limit.Token) is { } picture
                ? $"<img src=\"data:{ImageFile.ContentTypeOf(key)};base64,{Convert.ToBase64String(picture)}\" alt=\"\">" : "";
        }
        // A report card without its logo is better than none.
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException && !stop.IsCancellationRequested)
        {
            log.LogWarning(error, "The logo {Key} could not be read for a report card", key);
            return "";
        }
    }

    private static Dictionary<string, string> Row(params (string Name, string Value)[] values) =>
        values.ToDictionary(row => row.Name, row => row.Value, StringComparer.OrdinalIgnoreCase);

    private static string Number(decimal? value) => value?.ToString("0.##", CultureInfo.InvariantCulture) ?? "-";

    private sealed record Card(string Name, string AdmissionNo, string Class, string Teacher, string Session, string Term,
        int TestPart, decimal Average, int OnTime, int Late, int Absent, string? TeacherComment, string? HeadComment,
        DateOnly? NextTerm, IReadOnlyList<CardLine> Lines, IReadOnlyDictionary<string, int> Behaviour);

    private sealed record CardLine(string Subject, decimal Tests, decimal? Exam, string Grade);
}
