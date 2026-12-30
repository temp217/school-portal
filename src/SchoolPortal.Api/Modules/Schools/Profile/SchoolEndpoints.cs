namespace SchoolPortal.Api.Modules.Schools;

public static class SchoolEndpoints
{
    public static void MapSchool(this IEndpointRouteBuilder app)
    {
        var school = app.MapGroup("/school").WithTags("School");
        school.MapGet("/", Get).RequireAuthorization(Policies.Member).WithSummary("The school you are working in");
        school.MapPut("/", Update).RequireAuthorization(Policies.Proprietor).WithSummary("Change the name or address");
    }

    private static async Task<Ok<SchoolResponse>> Get(
        AppDbContext db, ICurrentSchool current, IFileStore files, CancellationToken stop) =>
        // Schools has no school filter, so the id must come from the login.
        TypedResults.Ok(SchoolResponse.From(
            await db.Schools.SingleAsync(row => row.Id == current.SchoolId, stop), files));

    private static async Task<Ok<SchoolResponse>> Update(
        UpdateSchoolRequest request, AppDbContext db, ICurrentSchool current, IFileStore files,
        CancellationToken stop)
    {
        var school = await db.Schools.SingleAsync(row => row.Id == current.SchoolId, stop);
        school.Name = request.Name;
        school.Address = request.Address;
        await db.SaveChangesAsync(stop);
        return TypedResults.Ok(SchoolResponse.From(school, files));
    }
}
