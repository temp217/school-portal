using Microsoft.AspNetCore.Mvc;

namespace SchoolPortal.Api.Modules.Students;

public static class UploadStudentsEndpoints
{
    public static void MapUploadStudents(this IEndpointRouteBuilder app)
    {
        var uploads = app.MapGroup("/classes/{classId:guid}").WithTags("Pupils")
            .RequireAuthorization(Policies.ClassTeacher);
        uploads.MapGet("/student-template", Template)
            .WithSummary("Download the empty Excel file for adding many pupils to your own class");
        uploads.MapPost("/student-uploads/preview", Preview).DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(ExcelFile.MaxRequestBytes))
            .WithSummary("Check an Excel file of new pupils. Nothing is saved");
        uploads.MapPost("/student-uploads", Save).DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(ExcelFile.MaxRequestBytes))
            .WithSummary("Add the pupils in the file you previewed to your own class");
    }

    private static FileContentHttpResult Template(Guid classId) =>
        TypedResults.File(StudentWorkbook.Template(), ExcelFile.ContentType, "pupils.xlsx");

    private static async Task<Results<Ok<StudentUploadPreviewResponse>, ProblemHttpResult>> Preview(
        Guid classId, IFormFile file, UploadStudentsService service, CancellationToken stop) =>
        await service.Preview(classId, await ExcelFile.Bytes(file, stop), stop) switch
        {
            StudentUploadPreviewResponse preview => TypedResults.Ok(preview),
            FileNotReadable => ExcelFile.NotReadable(),
            WrongPupilColumns => WrongColumns(),
            NoTerm => Problems.Conflict(Problems.NoCurrentTerm),
        };

    private static async Task<Results<Ok<StudentsSavedResponse>, ProblemHttpResult>> Save(
        Guid classId, IFormFile file, [FromForm, Required, StringLength(100)] string confirmCode,
        UploadStudentsService service, CancellationToken stop) =>
        await service.Save(classId, await ExcelFile.Bytes(file, stop), confirmCode, stop) switch
        {
            StudentsSavedResponse saved => TypedResults.Ok(saved),
            FileNotReadable => ExcelFile.NotReadable(),
            WrongPupilColumns => WrongColumns(),
            NotThePreviewedFile => Problems.Conflict("This is not the file you previewed. Preview it again."),
            RowsNeedFixing => Problems.Conflict("Some rows have a problem. Correct them and preview the file again."),
            NothingToSave => Problems.Conflict("There are no new pupils in this file."),
            NoTerm => Problems.Conflict(Problems.NoCurrentTerm),
        };

    private static ProblemHttpResult WrongColumns() => Problems.BadRequest(
        "The first sheet needs the columns Admission number, First name and Last name. Use the template.");
}
