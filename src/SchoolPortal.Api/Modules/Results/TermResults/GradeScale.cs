namespace SchoolPortal.Api.Modules.Results;

/// <summary>Tests count for 40 and the exam for 60. Change the grades here if the school uses others.</summary>
public static class GradeScale
{
    public const decimal TestPart = 40;
    public const decimal ExamPart = 60;

    /// <summary>All of a child's tests in one subject, scaled to 40.</summary>
    public static decimal TestTotal(IReadOnlyCollection<(decimal Score, decimal MaxScore)> tests) =>
        tests.Count == 0 ? 0 : Math.Round(tests.Sum(row => row.Score) / tests.Sum(row => row.MaxScore) * TestPart,
            2, MidpointRounding.AwayFromZero);

    public static string For(decimal total) => total switch
    {
        >= 70 => "A",
        >= 60 => "B",
        >= 50 => "C",
        >= 45 => "D",
        >= 40 => "E",
        _ => "F"
    };
}
