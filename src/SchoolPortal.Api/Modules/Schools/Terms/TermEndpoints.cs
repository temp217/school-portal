namespace SchoolPortal.Api.Modules.Schools;

public static class TermEndpoints
{
    public static void MapTerms(this IEndpointRouteBuilder app)
    {
        var terms = app.MapGroup("/terms").WithTags("Terms");
        terms.MapGet("/", List).RequireAuthorization(Policies.Member).WithSummary("All terms, newest first");
        terms.MapPost("/", Create).RequireAuthorization(Policies.Manager).WithSummary("Add a term");
        terms.MapPost("/{termId:guid}/make-current", MakeCurrent).RequireAuthorization(Policies.Manager)
            .WithSummary("Start using this term. Copies the teachers. Class teachers then pick their pupils");
    }

    private static async Task<Ok<List<TermResponse>>> List(AppDbContext db, CancellationToken stop) =>
        TypedResults.Ok(await db.Terms.OrderByDescending(row => row.StartsOn)
            .Select(row => new TermResponse(row.Id, row.Session, row.Name, row.StartsOn, row.EndsOn, row.IsCurrent))
            .ToListAsync(stop));

    private static async Task<Ok<TermResponse>> Create(
        CreateTermRequest request, AppDbContext db, CancellationToken stop)
    {
        var term = new Term
        {
            Session = request.Session, Name = request.Name, StartsOn = request.StartsOn, EndsOn = request.EndsOn
        };
        db.Terms.Add(term);
        await db.SaveChangesAsync(stop);
        return TypedResults.Ok(
            new TermResponse(term.Id, term.Session, term.Name, term.StartsOn, term.EndsOn, term.IsCurrent));
    }

    private static async Task<Results<NoContent, NotFound>> MakeCurrent(
        Guid termId, AppDbContext db, CancellationToken stop)
    {
        // Two steps in one transaction, because the database allows only one current term.
        await using var transaction = await db.Database.BeginTransactionAsync(stop);
        var before = await db.CurrentTermId(stop);
        await db.Terms.Where(row => row.IsCurrent && row.Id != termId)
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.IsCurrent, false), stop);
        var changed = await db.Terms.Where(row => row.Id == termId)
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.IsCurrent, true), stop);
        if (changed == 0)
            return TypedResults.NotFound();
        if (before is { } last && last != termId)
            await CopyTeachers(db, last, termId, stop);

        await transaction.CommitAsync(stop);
        return TypedResults.NoContent();
    }

    /// <summary>Only into a term that has no teachers yet, so going back to a term does not change it.</summary>
    private static async Task CopyTeachers(AppDbContext db, Guid from, Guid to, CancellationToken stop)
    {
        if (await db.ClassTeachers.AnyAsync(row => row.TermId == to, stop))
            return;
        var rows = await db.ClassTeachers.AsNoTracking().Where(row => row.TermId == from
            && db.SchoolMembers.Any(member => member.UserId == row.TeacherId
                && member.Role == SchoolRole.Teacher && member.Status == MemberStatus.Active)).ToListAsync(stop);
        db.ClassTeachers.AddRange(rows.Select(row => new ClassTeacher
        {
            TermId = to, ClassId = row.ClassId, TeacherId = row.TeacherId, SubjectId = row.SubjectId
        }));
        await db.SaveChangesAsync(stop);
    }
}
