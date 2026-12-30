namespace SchoolPortal.Api.Modules.Results;

public static class GradingEndpoints
{
    public static void MapGrading(this IEndpointRouteBuilder app)
    {
        var grading = app.MapGroup("/school/grading").WithTags("Term results");
        grading.MapGet("/", Get).RequireAuthorization(Policies.Member)
            .WithSummary("The grades, and what the tests and the exam count for");
        grading.MapPut("/", Save).RequireAuthorization(Policies.Head)
            .WithSummary("Change them. Approved results stay as they are, and the others are worked out again");
    }

    private static async Task<Ok<GradingResponse>> Get(GradingService grading, CancellationToken stop) =>
        TypedResults.Ok(await ToResponse(grading, stop));

    private static async Task<Results<Ok<GradingResponse>, ProblemHttpResult>> Save(
        SaveGradingRequest request, AppDbContext db, GradingService grading, ClassResultsService service,
        ICurrentSchool current, ICurrentUser currentUser, CancellationToken stop)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(stop);
        // Every class waits, so no exam score can be saved with the old split while it changes.
        await db.Database.ExecuteSqlAsync(
            $"""SELECT 1 FROM "Classes" WHERE "SchoolId" = {current.SchoolId} ORDER BY "Id" FOR UPDATE""", stop);
        var before = await grading.Get(stop);
        if (before.TestPart != request.TestPart && await grading.HasExamScores(stop))
            return Problems.Conflict($"This term already has exam scores out of {before.ExamPart}, so the split "
                + "cannot change now. Change it next term, before the first exam scores.");

        var school = await db.Schools.SingleAsync(row => row.Id == current.SchoolId, stop);
        school.Grading = new GradingRules
        {
            TestPart = request.TestPart,
            Grades = [.. request.Grades.OrderByDescending(row => row.From)
                .Select(row => new GradingRule { Grade = row.Grade.Trim(), From = row.From })]
        };
        var after = await SaveAndRead();
        db.Audit(currentUser.Id, "GradingChanged", $"Schools/{school.Id}", $"{Text(before)} -> {Text(after)}");
        await service.CalculateDrafts(stop);
        await db.SaveChangesAsync(stop);
        await transaction.CommitAsync(stop);
        return TypedResults.Ok(await ToResponse(grading, stop));

        async Task<GradeScale> SaveAndRead()
        {
            await db.SaveChangesAsync(stop);
            return await grading.Get(stop);
        }
    }

    private static string Text(GradeScale scale) =>
        $"tests {scale.TestPart}, {string.Join(", ", scale.Grades.Select(step => $"{step.Grade} from {step.From}"))}";

    private static async Task<GradingResponse> ToResponse(GradingService grading, CancellationToken stop)
    {
        var scale = await grading.Get(stop);
        return new GradingResponse(scale.TestPart, scale.ExamPart, scale.Grades, !await grading.HasExamScores(stop));
    }
}
