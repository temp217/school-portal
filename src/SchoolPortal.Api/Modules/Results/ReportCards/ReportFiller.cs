using System.Text.Encodings.Web;
using System.Text.RegularExpressions;

namespace SchoolPortal.Api.Modules.Results;

/// <summary>
/// Puts values in the blanks of a school's report card, such as {{StudentName}}. A part between {{#Subjects}} and
/// {{/Subjects}} is repeated. Both may be inside an HTML comment, because browsers move loose text out of a table.
/// </summary>
public static partial class ReportFiller
{
    public const string Subjects = nameof(Subjects);
    public const string Behaviour = nameof(Behaviour);

    /// <summary>Every blank, and what goes in it.</summary>
    public static readonly IReadOnlyList<ReportBlank> Blanks =
    [
        new("SchoolName", "Name of the school"), new("SchoolAddress", "Address of the school"),
        new("SchoolLogo", "The logo, as a picture"), new("MainColour", "The school's main colour, for the design"),
        new("StudentName", "Name of the pupil"), new("AdmissionNo", "Admission number"),
        new("Class", "Class in that term"), new("ClassTeacher", "Name of the class teacher"),
        new("Session", "School year, such as 2026/2027"), new("Term", "First, Second or Third"),
        new("TestPart", "What the tests count for"), new("ExamPart", "What the exam counts for"),
        new("Average", "Average of all subjects"),
        new("DaysOpen", "Days with a confirmed register"), new("DaysPresent", "Days the pupil came, also when late"),
        new("DaysLate", "Days the pupil came late"), new("DaysAbsent", "Days the pupil was absent"),
        new("TeacherComment", "The class teacher's comment"), new("HeadComment", "The head's comment"),
        new("NextTermBegins", "First day of the next term, from the Terms page"),
        new("Subject", "Name of the subject", Subjects), new("Tests", "Total of the tests", Subjects),
        new("Exam", "Exam score", Subjects), new("Total", "Tests and exam together", Subjects),
        new("Grade", "Grade of the subject", Subjects),
        new("Trait", "Such as Neatness", Behaviour), new("Rating", "From 1 to 5", Behaviour)
    ];

    // The values are all escaped, except these two, which we make ourselves.
    private static readonly HashSet<string> Ready = new(StringComparer.OrdinalIgnoreCase) { "SchoolLogo", "MainColour" };

    [GeneratedRegex(@"(?:<!--\s*)?\{\{#(?<part>\w+)\}\}(?:\s*-->)?(?<inside>.*?)(?:<!--\s*)?\{\{/\k<part>\}\}(?:\s*-->)?|\{\{\s*(?<blank>\w+)\s*\}\}",
        RegexOptions.Singleline | RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 2000)]
    private static partial Regex Places();

    [GeneratedRegex(@"\{\{\s*(?<blank>\w+)\s*\}\}")]
    private static partial Regex BlankInside();

    // A meta tag could send the reader to another page, and ours come first anyway.
    [GeneratedRegex(@"<\s*(meta|base)\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex HeadTags();

    [GeneratedRegex(@"<\s*(script|iframe|object|embed|form)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Active();

    [GeneratedRegex(@"<\s*img\b[^>]*\bsrc\s*=\s*[""']?\s*(https?:)?//", RegexOptions.IgnoreCase)]
    private static partial Regex OutsidePicture();

    /// <summary>What is wrong with a template, in words for the person who uploads it. Null when it can be used.</summary>
    public static string? ProblemWith(string html)
    {
        if (Active().Match(html) is { Success: true } active)
            return $"The file contains <{active.Groups[1].Value}>, which a report card cannot use. Remove it.";
        if (OutsidePicture().IsMatch(html))
            return "The file shows a picture from the internet, which will not appear. Put the picture inside the file, or use {{SchoolLogo}}.";
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string? wrong = null;
        string left;
        try
        {
            left = Places().Replace(html, match =>
            {
                if (match.Groups["blank"] is { Success: true } blank)
                    Check(blank.Value, null);
                else if (!IsPart(match.Groups["part"].Value))
                    wrong ??= $"The app does not know the part {{{{#{match.Groups["part"].Value}}}}}.";
                else
                    foreach (Match inside in BlankInside().Matches(match.Groups["inside"].Value))
                        Check(inside.Groups["blank"].Value, match.Groups["part"].Value);
                return "";
            });
        }
        catch (RegexMatchTimeoutException)
        {
            return "The app could not read this file. Start again from the sample.";
        }
        if (left.Contains("{{") || left.Contains("}}"))
            return "A blank is not complete. Each one needs two brackets on both sides, and each repeated part needs its end, such as {{/Subjects}}.";
        if (wrong is not null)
            return wrong;
        return names.Contains("StudentName") ? null : "The file has no {{StudentName}}, so nobody could tell whose report it is.";

        void Check(string name, string? part)
        {
            names.Add(name);
            if (Blanks.FirstOrDefault(row => Same(row.Name, name)) is not { } known)
                wrong ??= $"The app does not know the blank {{{{{name}}}}}. Check its spelling in the list.";
            else if (known.RepeatedIn is { } needed && !Same(needed, part))
                wrong ??= $"{{{{{known.Name}}}}} must be between {{{{#{needed}}}}} and {{{{/{needed}}}}}.";
        }
    }

    /// <summary>
    /// The whole page. The rules in front stop scripts and anything from other websites, so a template cannot do
    /// harm on the phone of a parent or send a child's data away.
    /// </summary>
    public static string Fill(string html, ReportValues values, bool isDraft)
    {
        var filled = Places().Replace(HeadTags().Replace(html, " "), match =>
            match.Groups["blank"] is { Success: true } blank
                ? Value(blank.Value, values.Single)
                : string.Concat((Same(match.Groups["part"].Value, Subjects) ? values.Subjects : values.Behaviour)
                    .Select(row => BlankInside().Replace(match.Groups["inside"].Value, inside =>
                        Value(inside.Groups["blank"].Value, row.ContainsKey(inside.Groups["blank"].Value) ? row : values.Single)))));
        return $"""
            <!DOCTYPE html><html><head><meta charset="utf-8"><meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'; img-src data:; font-src data:; form-action 'none'; base-uri 'none'">
            {(isDraft ? "<div style=\"padding:6px;border:2px solid #a92a18;color:#a92a18;text-align:center;font:bold 14px Arial\">DRAFT. The head has not released this result.</div>" : "")}
            {filled}
            """;
    }

    private static string Value(string name, IReadOnlyDictionary<string, string> values) =>
        !values.TryGetValue(name, out var value) ? "" : Ready.Contains(name) ? value : HtmlEncoder.Default.Encode(value);

    private static bool IsPart(string name) => Same(name, Subjects) || Same(name, Behaviour);
    private static bool Same(string? one, string? other) => string.Equals(one, other, StringComparison.OrdinalIgnoreCase);
}

/// <summary>RepeatedIn is empty for a blank that is filled in once.</summary>
public sealed record ReportBlank(string Name, string Meaning, string? RepeatedIn = null);

/// <summary>The names are read without looking at capitals.</summary>
public sealed record ReportValues(
    IReadOnlyDictionary<string, string> Single,
    IReadOnlyList<IReadOnlyDictionary<string, string>> Subjects,
    IReadOnlyList<IReadOnlyDictionary<string, string>> Behaviour);
