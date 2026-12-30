using Microsoft.AspNetCore.Mvc;

namespace SchoolPortal.Api.Modules.Students;

public static class PhotoEndpoints
{
    public static void MapPhotos(this IEndpointRouteBuilder app)
    {
        var tagged = app.MapGroup("").WithTags("Photos");
        // No antiforgery token, because the login is a header and not a cookie.
        tagged.MapPost("/students/{studentId:guid}/photos", Upload).RequireAuthorization(Policies.ChildClassTeacher)
            .DisableAntiforgery().WithMetadata(new RequestSizeLimitAttribute(ImageFile.MaxBytes + 100_000))
            .WithSummary("Add a photo of a child in your class. JPEG, PNG or WebP, up to 5 MB");
        tagged.MapGet("/students/{studentId:guid}/photos", List).RequireAuthorization(Policies.ChildViewer)
            .WithSummary("A child's photos, with links that work for 10 minutes");
        tagged.MapPut("/students/{studentId:guid}/photos/{photoId:guid}", Update)
            .RequireAuthorization(Policies.ChildClassTeacher).WithSummary("Change, hide or make it the main photo");
        tagged.MapGet("/photos/{token}", Open).AllowAnonymous().WithSummary("Open a photo from its link");
    }

    private static async Task<Results<Ok<PhotoResponse>, ProblemHttpResult>> Upload(
        Guid studentId, IFormFile file, AppDbContext db, IFileStore store, SchoolFolders folders,
        PhotoLinks links, ICurrentUser currentUser, CancellationToken stop,
        [FromForm, StringLength(200)] string? caption = null, [FromForm] DateOnly? takenOn = null)
    {
        var image = await ImageFile.Read(file, stop);
        if (image.Problem is not null)
            return Problems.BadRequest(image.Problem);

        var photo = new StudentPhoto
        {
            StudentId = studentId, Caption = caption, TakenOn = takenOn, UploadedById = currentUser.Id,
            FileKey = $"{await folders.Current(stop)}/students/{studentId}/{Guid.NewGuid():N}.{image.Ending}"
        };
        await store.Save(photo.FileKey, image.Bytes, FileAccessLevel.Private, stop);
        try
        {
            db.StudentPhotos.Add(photo);
            await db.SaveChangesAsync(stop);
        }
        catch
        {
            await store.Delete(photo.FileKey, FileAccessLevel.Private);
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

    private static async Task<Results<FileStreamHttpResult, NotFound>> Open(
        string token, PhotoLinks links, IFileStore store, HttpResponse response, CancellationToken stop)
    {
        if (links.Read(token) is not { } key || await store.OpenPrivate(key, stop) is not { } photo)
            return TypedResults.NotFound();

        response.Headers.CacheControl = "private, max-age=600";
        response.Headers.XContentTypeOptions = "nosniff";
        return TypedResults.Stream(photo, ImageFile.ContentTypeOf(key));
    }
}
