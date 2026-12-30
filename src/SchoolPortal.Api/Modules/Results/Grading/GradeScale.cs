namespace SchoolPortal.Api.Modules.Results;

/// <summary>How one school marks: how much the tests count for, and the lowest total of each grade.</summary>
public sealed record GradeScale(int TestPart, IReadOnlyList<GradeStep> Grades)
{
    /// <summary>For a school whose head has not changed anything.</summary>
    public static readonly GradeScale Default = new(40,
        [new("A", 70), new("B", 60), new("C", 50), new("D", 45), new("E", 40), new("F", 0)]);

    /// <summary>The exam counts for the rest of the 100.</summary>
    public int ExamPart => 100 - TestPart;

    /// <summary>All of a child's tests in one subject, scaled to the test part.</summary>
    public decimal TestTotal(IReadOnlyCollection<(decimal Score, decimal MaxScore)> tests) =>
        tests.Count == 0 ? 0 : Math.Round(tests.Sum(row => row.Score) / tests.Sum(row => row.MaxScore) * TestPart,
            2, MidpointRounding.AwayFromZero);

    public string For(decimal total) => Grades.OrderByDescending(step => step.From).First(step => total >= step.From).Grade;
}

public sealed record GradeStep(string Grade, int From);
