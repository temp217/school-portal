namespace SchoolPortal.Api.Modules.Schools;

public static class TermEndpoints
{
    public static void MapTerms(this IEndpointRouteBuilder app)
    {
        var terms = app.MapGroup("/terms").WithTags("Terms");
        terms.MapGet("/", List).RequireAuthorization(Policies.Member).WithSummary("All terms, newest first");
        terms.MapPost("/", Create).RequireAuthorization(Policies.Manager).WithSummary("Add a term");
        terms.MapPost("/{termId:guid}/make-current", MakeCurrent).RequireAuthorization(Policies.Manager)
            .WithSummary("Start using this term. Put pupils in classes again after this");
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
        await db.Terms.Where(row => row.IsCurrent && row.Id != termId)
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.IsCurrent, false), stop);
        var changed = await db.Terms.Where(row => row.Id == termId)
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.IsCurrent, true), stop);
        if (changed == 0)
            return TypedResults.NotFound();

        await transaction.CommitAsync(stop);
        return TypedResults.NoContent();
    }
}
