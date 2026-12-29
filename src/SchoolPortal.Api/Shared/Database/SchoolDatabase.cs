namespace SchoolPortal.Api.Shared.Database;

/// <summary>
/// Opens the database as one known school when there is no login for it: accepting an invite, and
/// the background job. The usual school filter and checks still apply.
/// Never pass a school id that came from the URL or the request body.
/// </summary>
public sealed class SchoolDatabase(DbContextOptions<AppDbContext> options)
{
    public AppDbContext Open(Guid schoolId) => new(options, new KnownSchool(schoolId));

    private sealed record KnownSchool(Guid? SchoolId) : ICurrentSchool;
}
