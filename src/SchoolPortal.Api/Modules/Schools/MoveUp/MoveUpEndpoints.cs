namespace SchoolPortal.Api.Modules.Schools;

/// <summary>At the start of a school year, the head moves each class of last year to its next class.</summary>
public static class MoveUpEndpoints
{
    private const string NotNow = "Classes move up at the start of a new school year. Add its first term and make "
        + "it the current term first.";

    public static void MapMoveUp(this IEndpointRouteBuilder app)
    {
        var moveUp = app.MapGroup("/classes/{classId:guid}/move-up").WithTags("Classes").RequireAuthorization(Policies.Head);
        moveUp.MapGet("/", List).WithSummary("Who was in this class at the end of last school year");
        moveUp.MapPost("/", Move)
            .WithSummary("Move them to the next class, except those who repeat. Safe to run again");
    }

    private static async Task<Results<Ok<MoveUpListResponse>, NotFound, ProblemHttpResult>> List(
        Guid classId, AppDbContext db, CancellationToken stop)
    {
        if (!await db.Classes.AnyAsync(row => row.Id == classId, stop))
            return TypedResults.NotFound();
        if (await LastYear(db, stop) is not { } terms)
            return Problems.Conflict(NotNow);

        return TypedResults.Ok(new MoveUpListResponse($"{terms.Last.Session} {terms.Last.Name}",
            await db.PupilsIn(classId, terms.Last.Id).Select(pupil => new MoveUpPupilResponse(
                pupil.Id, pupil.AdmissionNo, pupil.FirstName, pupil.LastName,
                pupil.Enrolments.Where(row => row.TermId == terms.CurrentId)
                    .Select(row => row.Class.Name + (row.Class.Arm == "" ? "" : " " + row.Class.Arm)).FirstOrDefault()))
                .ToListAsync(stop)));
    }

    private static async Task<Results<Ok<MovedUpResponse>, NotFound, ProblemHttpResult>> Move(
        Guid classId, MoveUpRequest request, AppDbContext db, ICurrentUser currentUser, CancellationToken stop)
    {
        if (!await db.Classes.AnyAsync(row => row.Id == classId, stop))
            return TypedResults.NotFound();
        if (request.ToClassId == classId)
            return Problems.BadRequest("Choose another class. Pupils who stay here are marked as repeating.");
        if (await LastYear(db, stop) is not { } terms)
            return Problems.Conflict(NotNow);

        var pupils = await db.PupilsIn(classId, terms.Last.Id).ToListAsync(stop);
        var repeating = request.RepeatingIds.ToHashSet();
        if (!repeating.IsSubsetOf(pupils.Select(pupil => pupil.Id)))
            return Problems.BadRequest("One or more of these pupils was not in this class last year.");

        // Those who have a class already were placed by hand or by an earlier run.
        var placed = (await db.Enrolments.Where(row => row.TermId == terms.CurrentId).Select(row => row.StudentId)
            .ToListAsync(stop)).ToHashSet();
        var waiting = pupils.Where(pupil => !placed.Contains(pupil.Id)).ToList();
        var leaving = waiting.Where(pupil => !repeating.Contains(pupil.Id)).ToList();
        foreach (var pupil in waiting)
            if (repeating.Contains(pupil.Id) || request.ToClassId is not null)
                db.Enrolments.Add(new Enrolment
                {
                    StudentId = pupil.Id, TermId = terms.CurrentId,
                    ClassId = repeating.Contains(pupil.Id) ? classId : request.ToClassId!.Value
                });
            else
                (pupil.Status, pupil.CardCode) = (StudentStatus.Finished, null);

        var done = new MovedUpResponse(request.Finished ? 0 : leaving.Count, waiting.Count - leaving.Count,
            request.Finished ? leaving.Count : 0, pupils.Count - waiting.Count);
        if (waiting.Count > 0)
            db.Audit(currentUser.Id, "ClassMovedUp", $"Classes/{classId}",
                $"{(request.Finished ? "Finished school" : $"To class {request.ToClassId}")}: {leaving.Count}, repeating: {done.Repeating}");
        await db.SaveChangesAsync(stop);
        return TypedResults.Ok(done);
    }

    /// <summary>Null when the term before the current one is in the same school year, or there is none.</summary>
    private static async Task<(Term Last, Guid CurrentId)?> LastYear(AppDbContext db, CancellationToken stop)
    {
        if (await db.Terms.AsNoTracking().SingleOrDefaultAsync(row => row.IsCurrent, stop) is not { } current)
            return null;
        var last = await db.Terms.AsNoTracking().Where(row => row.StartsOn < current.StartsOn)
            .OrderByDescending(row => row.StartsOn).FirstOrDefaultAsync(stop);
        return last is null || last.Session == current.Session ? null : (last, current.Id);
    }
}
