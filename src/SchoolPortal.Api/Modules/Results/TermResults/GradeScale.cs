namespace SchoolPortal.Api.Modules.Results;

/// <summary>Tests count for 40 and the exam for 60. Change the grades here if the school uses others.</summary>
public static class GradeScale
{
    public const decimal TestPart = 40;
    public const decimal ExamPart = 60;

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
