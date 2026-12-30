using Microsoft.AspNetCore.Mvc;

namespace SchoolPortal.Api.Modules.Schools;

/// <summary>The logo and colours of a school. GET /school returns them too, after login.</summary>
public static class BrandingEndpoints
{
    public static void MapBranding(this IEndpointRouteBuilder app)
    {
        var school = app.MapGroup("/school").WithTags("School").RequireAuthorization(Policies.Proprietor);
        // No antiforgery token, because the login is a header and not a cookie.
        school.MapPut("/logo", SaveLogo).DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(ImageFile.MaxBytes + 100_000))
            .WithSummary("Set the logo, which is also the background image. JPEG, PNG or WebP, up to 5 MB");
        school.MapDelete("/logo", RemoveLogo).WithSummary("Remove the logo");
        school.MapPut("/theme", SaveTheme).WithSummary("Set the school's five colours");
        school.MapDelete("/theme", RemoveTheme).WithSummary("Go back to the default colours");

        app.MapGet("/branding/{joinCode}", Find).WithTags("School")
            .AllowAnonymous().RequireRateLimiting(RateLimits.PerAddress)
            .WithSummary("The name, logo and colours behind a school code, for the login page");
    }

    /// <summary>
    /// Open to anybody, so it returns only what the login page shows. The code opens no school data:
    /// everything else still takes the school from the login.
    /// </summary>
    private static async Task<Results<Ok<BrandingResponse>, ProblemHttpResult>> Find(
        string joinCode, AppDbContext db, IFileStore files, CancellationToken stop)
    {
        var code = joinCode.Trim().ToUpperInvariant();
        var school = await db.Schools.AsNoTracking()
            .SingleOrDefaultAsync(row => row.JoinCode == code && row.Status == SchoolStatus.Active, stop);
        return school is null
            ? Problems.NotFound("We could not find that school. Check the code and try again.")
            : TypedResults.Ok(BrandingResponse.From(SchoolResponse.From(school, files)));
    }

    private static async Task<Results<Ok<SchoolResponse>, ProblemHttpResult>> SaveLogo(
        IFormFile file, AppDbContext db, ICurrentSchool current, IFileStore files, SchoolFolders folders,
        CancellationToken stop)
    {
        var image = await ImageFile.Read(file, stop);
        if (image.Problem is not null)
            return Problems.BadRequest(image.Problem);

        var school = await Mine(db, current, stop);
        var old = school.LogoKey;
        // A new name each time, so browsers do not keep showing the old logo.
        var key = $"{await folders.Current(stop)}/logo/{Guid.NewGuid():N}.{image.Ending}";
        await files.Save(key, image.Bytes, FileAccessLevel.Public, stop);
        try
        {
            school.LogoKey = key;
            await db.SaveChangesAsync(stop);
        }
        catch
        {
            await files.Delete(key, FileAccessLevel.Public);
            throw;
        }
        if (old is not null)
            await files.Delete(old, FileAccessLevel.Public);
        return TypedResults.Ok(SchoolResponse.From(school, files));
    }

    private static async Task<NoContent> RemoveLogo(
        AppDbContext db, ICurrentSchool current, IFileStore files, CancellationToken stop)
    {
        var school = await Mine(db, current, stop);
        if (school.LogoKey is { } key)
        {
            school.LogoKey = null;
            await db.SaveChangesAsync(stop);
            await files.Delete(key, FileAccessLevel.Public);
        }
        return TypedResults.NoContent();
    }

    private static async Task<Ok<SchoolResponse>> SaveTheme(
        SaveThemeRequest request, AppDbContext db, ICurrentSchool current, IFileStore files, CancellationToken stop)
    {
        var school = await Mine(db, current, stop);
        school.Theme = new SchoolTheme
        {
            Primary = request.Primary, Secondary = request.Secondary, Accent = request.Accent,
            Background = request.Background, Text = request.Text
        };
        await db.SaveChangesAsync(stop);
        return TypedResults.Ok(SchoolResponse.From(school, files));
    }

    private static async Task<NoContent> RemoveTheme(AppDbContext db, ICurrentSchool current, CancellationToken stop)
    {
        (await Mine(db, current, stop)).Theme = null;
        await db.SaveChangesAsync(stop);
        return TypedResults.NoContent();
    }

    // Schools has no school filter, so the id must come from the login.
    private static Task<School> Mine(AppDbContext db, ICurrentSchool current, CancellationToken stop) =>
        db.Schools.SingleAsync(row => row.Id == current.SchoolId, stop);
}
