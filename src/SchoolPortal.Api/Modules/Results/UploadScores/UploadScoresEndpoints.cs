using Microsoft.AspNetCore.Mvc;

namespace SchoolPortal.Api.Modules.Results;

public static class UploadScoresEndpoints
{
    public static void MapUploadScores(this IEndpointRouteBuilder app)
    {
        var uploads = app.MapGroup("/classes/{classId:guid}").WithTags("Test scores")
            .RequireAuthorization(Policies.ClassMarker);
        uploads.MapGet("/score-template", Template)
            .WithSummary("Download the Excel file with your subjects and the pupil names filled in");
        uploads.MapPost("/score-uploads/preview", Preview).DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(ScoreWorkbook.MaxFileBytes + 100_000))
            .WithSummary("Check an Excel file. Nothing is saved");
        uploads.MapPost("/score-uploads", Save).DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(ScoreWorkbook.MaxFileBytes + 100_000))
            .WithSummary("Save the file you previewed, and alert the parents");
    }

    private static async Task<Results<FileContentHttpResult, ProblemHttpResult>> Template(
        Guid classId, AppDbContext db, SchoolAccess access, CancellationToken stop)
    {
        if (await db.CurrentTermId(stop) is not { } termId)
            return Problems.Conflict(Problems.NoCurrentTerm);
        var subjects = await access.SubjectsToMark(classId, stop);
        if (subjects.Count == 0)
            return Problems.Conflict("The school has no subjects yet.");
        var pupils = await db.PupilsIn(classId, termId).AsNoTracking().ToListAsync(stop);
        return TypedResults.File(ScoreWorkbook.Template(subjects, pupils), ScoreWorkbook.ContentType, "scores.xlsx");
    }

    private static async Task<Results<Ok<ScorePreviewResponse>, ProblemHttpResult>> Preview(
        Guid classId, IFormFile file, [FromForm, Required, StringLength(200)] string title,
        [FromForm, Range(1, 1000)] decimal maxScore, UploadScoresService service, CancellationToken stop) =>
        await service.Preview(classId, await Bytes(file, stop), title.Trim(), maxScore, stop) switch
        {
            ScorePreviewResponse preview => TypedResults.Ok(preview),
            FileNotReadable => NotReadable(),
            NoTerm => Problems.Conflict(Problems.NoCurrentTerm),
        };

    private static async Task<Results<Ok<ScoresSavedResponse>, ProblemHttpResult>> Save(
        Guid classId, IFormFile file, [FromForm, Required, StringLength(200)] string title,
        [FromForm, Range(1, 1000)] decimal maxScore, [FromForm, Required, StringLength(100)] string confirmCode,
        UploadScoresService service, CancellationToken stop) =>
        await service.Save(classId, await Bytes(file, stop), file.FileName, title.Trim(), maxScore, confirmCode, stop) switch
        {
            ScoresSaved saved => TypedResults.Ok(saved.Response),
            FileNotReadable => NotReadable(),
            NotThePreviewedFile => Problems.Conflict("This is not the file you previewed. Preview it again."),
            NothingToSave => Problems.Conflict("There is nothing to save in this file."),
            NoTerm => Problems.Conflict(Problems.NoCurrentTerm),
        };

    private static ProblemHttpResult NotReadable() =>
        Problems.BadRequest("Use an .xlsx file of up to 2 MB, with at most 40 sheets and 1000 rows on each.");

    private static async Task<byte[]> Bytes(IFormFile file, CancellationToken stop)
    {
        using var memory = new MemoryStream();
        await file.CopyToAsync(memory, stop);
        return memory.ToArray();
    }
}
