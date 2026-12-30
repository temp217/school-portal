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
        uploads.MapGet("/exam-template", ExamTemplate)
            .WithSummary("Download the Excel file for exam scores, with the test scores so far filled in, and a sheet for comments and behaviour");
        uploads.MapPost("/exam-uploads/preview", PreviewExam).DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(ExcelFile.MaxRequestBytes))
            .WithSummary("Check an Excel file of exam scores. Nothing is saved");
        uploads.MapPost("/exam-uploads", SaveExam).DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(ExcelFile.MaxRequestBytes))
            .WithSummary("Save the exam file you previewed. A score that is there already is changed");
        uploads.MapPost("/score-uploads/preview", Preview).DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(ExcelFile.MaxRequestBytes))
            .WithSummary("Check an Excel file. Nothing is saved");
        uploads.MapPost("/score-uploads", Save).DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(ExcelFile.MaxRequestBytes))
            .WithSummary("Save the file you previewed, and alert the parents");
    }

    private static Task<Results<FileContentHttpResult, ProblemHttpResult>> Template(
        Guid classId, AppDbContext db, SchoolAccess access, GradingService grading, CancellationToken stop) =>
        MakeTemplate(classId, false, db, access, grading, stop);

    private static Task<Results<FileContentHttpResult, ProblemHttpResult>> ExamTemplate(
        Guid classId, AppDbContext db, SchoolAccess access, GradingService grading, CancellationToken stop) =>
        MakeTemplate(classId, true, db, access, grading, stop);

    private static async Task<Results<FileContentHttpResult, ProblemHttpResult>> MakeTemplate(
        Guid classId, bool isExam, AppDbContext db, SchoolAccess access, GradingService grading, CancellationToken stop)
    {
        if (await db.CurrentTermId(stop) is not { } termId)
            return Problems.Conflict(Problems.NoCurrentTerm);
        var subjects = await access.SubjectsToMark(classId, stop);
        if (subjects.Count == 0)
            return Problems.Conflict("The school has no subjects yet.");
        var pupils = await db.PupilsIn(classId, termId).AsNoTracking().ToListAsync(stop);
        if (pupils.Count == 0)
            return Problems.Conflict("This class has no pupils this term yet.");
        if (!isExam)
            return TypedResults.File(ScoreWorkbook.Template(subjects, pupils), ExcelFile.ContentType, "scores.xlsx");

        var ids = subjects.ConvertAll(subject => subject.Id);
        var tests = await db.Tests.AsNoTracking().Include(test => test.Scores)
            .Where(test => test.ClassId == classId && test.TermId == termId && ids.Contains(test.SubjectId)).ToListAsync(stop);
        // Only the class teacher comments on a pupil. What is saved already is filled in.
        var notes = await access.IsClassTeacher(classId)
            ? await db.TermResults.AsNoTracking().Include(row => row.Behaviour).Where(row => row.TermId == termId
                && db.PupilsIn(classId, termId).Any(pupil => pupil.Id == row.StudentId)).ToListAsync(stop)
            : null;
        return TypedResults.File(
            ScoreWorkbook.ExamTemplate(subjects, pupils, tests, await grading.Get(stop), notes), ExcelFile.ContentType, "exam.xlsx");
    }

    private static async Task<Results<Ok<ScorePreviewResponse>, ProblemHttpResult>> Preview(
        Guid classId, IFormFile file, [FromForm, Required, StringLength(200)] string title,
        [FromForm, Range(1, 1000)] decimal maxScore, UploadScoresService service, CancellationToken stop) =>
        await service.Preview(classId, await ExcelFile.Bytes(file, stop), title.Trim(), maxScore, stop) switch
        {
            ScorePreviewResponse preview => TypedResults.Ok(preview),
            FileNotReadable => ExcelFile.NotReadable(),
            NoTerm => Problems.Conflict(Problems.NoCurrentTerm),
        };

    private static async Task<Results<Ok<ScoresSavedResponse>, ProblemHttpResult>> Save(
        Guid classId, IFormFile file, [FromForm, Required, StringLength(200)] string title,
        [FromForm, Range(1, 1000)] decimal maxScore, [FromForm, Required, StringLength(100)] string confirmCode,
        UploadScoresService service, CancellationToken stop) =>
        await service.Save(classId, await ExcelFile.Bytes(file, stop), file.FileName, title.Trim(), maxScore, confirmCode, stop) switch
        {
            ScoresSaved saved => TypedResults.Ok(saved.Response),
            FileNotReadable => ExcelFile.NotReadable(),
            NotThePreviewedFile => Problems.Conflict("This is not the file you previewed. Preview it again."),
            NothingToSave => Problems.Conflict("There is nothing to save in this file."),
            NoTerm => Problems.Conflict(Problems.NoCurrentTerm),
        };

    private static async Task<Results<Ok<ScorePreviewResponse>, ProblemHttpResult>> PreviewExam(
        Guid classId, IFormFile file, UploadScoresService service, CancellationToken stop) =>
        await service.PreviewExam(classId, await ExcelFile.Bytes(file, stop), stop) switch
        {
            ScorePreviewResponse preview => TypedResults.Ok(preview),
            FileNotReadable => ExcelFile.NotReadable(),
            NoTerm => Problems.Conflict(Problems.NoCurrentTerm),
        };

    private static async Task<Results<Ok<ExamFileSavedResponse>, ProblemHttpResult>> SaveExam(
        Guid classId, IFormFile file, [FromForm, Required, StringLength(100)] string confirmCode,
        UploadScoresService service, CancellationToken stop) =>
        await service.SaveExam(classId, await ExcelFile.Bytes(file, stop), confirmCode, stop) switch
        {
            ExamFileSavedResponse saved => TypedResults.Ok(saved),
            FileNotReadable => ExcelFile.NotReadable(),
            NotThePreviewedFile => Problems.Conflict("This is not the file you previewed. Preview it again."),
            NothingToSave => Problems.Conflict("There is nothing to save in this file."),
            NoTerm => Problems.Conflict(Problems.NoCurrentTerm),
            PupilNotInClass => Problems.Conflict("The pupils of this class have changed. Preview the file again."),
            ResultsLocked => Problems.Conflict(ClassResultsService.Locked),
            // The head changed the split in between.
            ScoreAboveMaximum => Problems.Conflict("What the exam counts for has changed. Preview the file again."),
        };
}
