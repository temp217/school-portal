namespace SchoolPortal.Api.Modules.Schools;

public static class SubjectEndpoints
{
    public static void MapSubjects(this IEndpointRouteBuilder app)
    {
        var subjects = app.MapGroup("/subjects").WithTags("Subjects");
        subjects.MapGet("/", List).RequireAuthorization(Policies.Staff).WithSummary("All subjects");
        subjects.MapPost("/", Create).RequireAuthorization(Policies.Manager).WithSummary("Add a subject");
        subjects.MapPut("/{subjectId:guid}", Rename).RequireAuthorization(Policies.Manager)
            .WithSummary("Rename a subject");
    }

    private static async Task<Ok<List<SubjectResponse>>> List(AppDbContext db, CancellationToken stop) =>
        TypedResults.Ok(await db.Subjects.OrderBy(row => row.Name)
            .Select(row => new SubjectResponse(row.Id, row.Name)).ToListAsync(stop));

    private static async Task<Results<Ok<SubjectResponse>, ProblemHttpResult>> Create(
        SaveSubjectRequest request, AppDbContext db, CancellationToken stop)
    {
        var name = request.Name.Trim();
        if (await IsTaken(db, name, null, stop))
            return Problems.Conflict("This subject already exists.");

        var subject = new Subject { Name = name };
        db.Subjects.Add(subject);
        await db.SaveChangesAsync(stop);
        return TypedResults.Ok(new SubjectResponse(subject.Id, subject.Name));
    }

    private static async Task<Results<Ok<SubjectResponse>, NotFound, ProblemHttpResult>> Rename(
        Guid subjectId, SaveSubjectRequest request, AppDbContext db, CancellationToken stop)
    {
        var name = request.Name.Trim();
        if (await db.Subjects.SingleOrDefaultAsync(row => row.Id == subjectId, stop) is not { } subject)
            return TypedResults.NotFound();
        if (await IsTaken(db, name, subjectId, stop))
            return Problems.Conflict("This subject already exists.");

        subject.Name = name;
        await db.SaveChangesAsync(stop);
        return TypedResults.Ok(new SubjectResponse(subject.Id, subject.Name));
    }

    // Excel treats "Maths" and "maths" as the same sheet name, so we must too.
    private static Task<bool> IsTaken(AppDbContext db, string name, Guid? except, CancellationToken stop) =>
        db.Subjects.AnyAsync(row => row.Name.ToLower() == name.ToLower() && row.Id != except, stop);
}
