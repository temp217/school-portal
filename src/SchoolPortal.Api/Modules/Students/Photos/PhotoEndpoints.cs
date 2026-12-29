using Microsoft.AspNetCore.Mvc;

namespace SchoolPortal.Api.Modules.Students;

public static class PhotoEndpoints
{
    public static void MapPhotos(this IEndpointRouteBuilder app)
    {
        var tagged = app.MapGroup("").WithTags("Photos");
        // No antiforgery token, because the login is a header and not a cookie.
        tagged.MapPost("/students/{studentId:guid}/photos", Upload).RequireAuthorization(Policies.ChildClassTeacher)
            .DisableAntiforgery().WithMetadata(new RequestSizeLimitAttribute(PhotoFile.MaxBytes + 100_000))
            .WithSummary("Add a photo of a child in your class. JPEG, PNG or WebP, up to 5 MB");
        tagged.MapGet("/students/{studentId:guid}/photos", List).RequireAuthorization(Policies.ChildViewer)
            .WithSummary("A child's photos, with links that work for 10 minutes");
        tagged.MapPut("/students/{studentId:guid}/photos/{photoId:guid}", Update)
            .RequireAuthorization(Policies.ChildClassTeacher).WithSummary("Change, hide or make it the main photo");
        tagged.MapGet("/photos/{token}", Open).AllowAnonymous().WithSummary("Open a photo from its link");
    }

    private static async Task<Results<Ok<PhotoResponse>, ProblemHttpResult>> Upload(
        Guid studentId, IFormFile file, AppDbContext db, IPhotoStore store, PhotoLinks links,
        ICurrentUser currentUser, ICurrentSchool school, CancellationToken stop,
        [FromForm, StringLength(200)] string? caption = null, [FromForm] DateOnly? takenOn = null)
    {
        if (file.Length > PhotoFile.MaxBytes)
            return Problems.BadRequest("The photo is larger than 5 MB.");
        using var memory = new MemoryStream();
        await file.CopyToAsync(memory, stop);
        var bytes = memory.ToArray();
        if (PhotoFile.EndingOf(bytes) is not { } ending)
            return Problems.BadRequest("Use a JPEG, PNG or WebP photo.");

        var photo = new StudentPhoto
        {
            StudentId = studentId, Caption = caption, TakenOn = takenOn, UploadedById = currentUser.Id,
            FileKey = $"{school.SchoolId}/{Guid.NewGuid():N}.{ending}"
        };
        await store.Save(photo.FileKey, bytes, stop);
        try
        {
            db.StudentPhotos.Add(photo);
            await db.SaveChangesAsync(stop);
        }
        catch
        {
            store.Delete(photo.FileKey);
            throw;
        }
        return TypedResults.Ok(new PhotoResponse(
            photo.Id, links.For(photo.FileKey), photo.Caption, photo.TakenOn, photo.IsHidden, false));
    }

    private static async Task<Ok<List<PhotoResponse>>> List(
        Guid studentId, AppDbContext db, SchoolAccess access, PhotoLinks links, CancellationToken stop)
    {
        var isStaff = await access.HasRole(SchoolAccess.Office) || await access.TeachesPupil(studentId);
        var photos = await db.StudentPhotos.AsNoTracking()
            .Where(row => row.StudentId == studentId && (isStaff || !row.IsHidden))
            .OrderByDescending(row => row.CreatedAt)
            .Select(row => new { Photo = row, IsMain = row.Student.MainPhotoId == row.Id }).ToListAsync(stop);
        return TypedResults.Ok(photos.Select(row => new PhotoResponse(row.Photo.Id, links.For(row.Photo.FileKey),
            row.Photo.Caption, row.Photo.TakenOn, row.Photo.IsHidden, row.IsMain)).ToList());
    }

    private static async Task<Results<NoContent, NotFound>> Update(
        Guid studentId, Guid photoId, UpdatePhotoRequest request, AppDbContext db, CancellationToken stop)
    {
        var photo = await db.StudentPhotos.Include(row => row.Student)
            .SingleOrDefaultAsync(row => row.Id == photoId && row.StudentId == studentId, stop);
        if (photo is null)
            return TypedResults.NotFound();

        photo.Caption = request.Caption;
        photo.IsHidden = request.IsHidden;
        if (request.IsMain)
            photo.Student.MainPhotoId = photo.Id;
        else if (photo.Student.MainPhotoId == photo.Id)
            photo.Student.MainPhotoId = null;
        await db.SaveChangesAsync(stop);
        return TypedResults.NoContent();
    }

    private static Results<FileStreamHttpResult, NotFound> Open(
        string token, PhotoLinks links, IPhotoStore store, HttpResponse response)
    {
        if (links.Read(token) is not { } key || store.Open(key) is not { } photo)
            return TypedResults.NotFound();

        response.Headers.CacheControl = "private, max-age=600";
        response.Headers.XContentTypeOptions = "nosniff";
        return TypedResults.Stream(photo, PhotoFile.ContentTypeOf(key));
    }
}
