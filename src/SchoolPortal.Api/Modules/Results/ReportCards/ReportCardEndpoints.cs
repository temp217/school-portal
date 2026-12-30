using System.Text;
using Microsoft.AspNetCore.Mvc;

namespace SchoolPortal.Api.Modules.Results;

public static class ReportCardEndpoints
{
    private const int MaxFileBytes = 1024 * 1024;

    public static void MapReportCards(this IEndpointRouteBuilder app)
    {
        app.MapGet("/students/{studentId:guid}/results/{termId:guid}/report", ForChild)
            .RequireAuthorization(Policies.ChildViewer).WithTags("Report cards")
            .WithSummary("The report card of one term, filled in. Parents get it after the head releases the results");

        var template = app.MapGroup("/school/report-template").WithTags("Report cards").RequireAuthorization(Policies.Proprietor);
        template.MapGet("/", Get).WithSummary("Which template the school uses, and every blank it can have");
        template.MapGet("/file", Download).WithSummary("Download the template, to change it. Our sample until you upload one");
        template.MapGet("/preview", Preview).WithSummary("The template filled in for a made-up pupil");
        template.MapPut("/", Save).DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(MaxFileBytes + 100_000))
            .WithSummary("Upload the school's own template: an HTML file of up to 1 MB");
        template.MapDelete("/", Remove).WithSummary("Go back to our sample");
    }

    private static async Task<Results<Ok<ReportCardResponse>, NotFound>> ForChild(
        Guid studentId, Guid termId, SchoolAccess access, ReportCardService reports, CancellationToken stop)
    {
        // The same rule as for the results: every teacher of the child passes the policy, but few see a draft.
        var seesDrafts = await access.HasRole(SchoolAccess.Office) || await access.IsClassTeacherOf(studentId);
        return await reports.For(studentId, termId, seesDrafts, stop) is { } report
            ? TypedResults.Ok(report) : TypedResults.NotFound();
    }

    private static async Task<Ok<ReportTemplateResponse>> Get(AppDbContext db, CancellationToken stop) =>
        TypedResults.Ok(await db.ReportTemplates.Select(row => new { row.FileName, row.UploadedAt })
            .SingleOrDefaultAsync(stop) is { } own
                ? new ReportTemplateResponse(own.FileName, own.UploadedAt, ReportFiller.Blanks)
                : new ReportTemplateResponse(null, null, ReportFiller.Blanks));

    private static async Task<FileContentHttpResult> Download(AppDbContext db, CancellationToken stop) =>
        // As a download and not a page, so a browser never opens it on our address.
        TypedResults.File(Encoding.UTF8.GetBytes(
            await db.ReportTemplates.Select(row => row.Html).SingleOrDefaultAsync(stop) ?? ReportCardService.Sample),
            "application/octet-stream", "report-card.html");

    private static async Task<Ok<ReportCardResponse>> Preview(ReportCardService reports, CancellationToken stop) =>
        TypedResults.Ok(await reports.Example(stop));

    private static async Task<Results<Ok<ReportTemplateResponse>, ProblemHttpResult>> Save(
        IFormFile file, AppDbContext db, ICurrentUser currentUser, SchoolClock clock, CancellationToken stop)
    {
        if (file.Length > MaxFileBytes)
            return Problems.BadRequest("The file is larger than 1 MB.");
        using var memory = new MemoryStream();
        await file.CopyToAsync(memory, stop);
        string html;
        try
        {
            html = new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(memory.ToArray()).TrimStart('\uFEFF');
        }
        catch (DecoderFallbackException)
        {
            html = "";
        }
        // A Word file or picture with another name is not text, and PostgreSQL cannot keep a zero character.
        if (!html.Contains('<') || html.Contains('\0'))
            return Problems.BadRequest("This is not an HTML file. Download the sample, change it, and save it as .html.");
        if (ReportFiller.ProblemWith(html) is { } problem)
            return Problems.BadRequest(problem);

        var template = await db.ReportTemplates.SingleOrDefaultAsync(stop);
        if (template is null)
            db.ReportTemplates.Add(template = new ReportTemplate { FileName = "", Html = "" });
        template.FileName = file.FileName.Length > 200 ? file.FileName[^200..] : file.FileName;
        template.Html = html;
        template.UploadedAt = clock.Now;
        db.Audit(currentUser.Id, "ReportTemplateChanged", $"ReportTemplates/{template.Id}", template.FileName);
        await db.SaveChangesAsync(stop);
        return TypedResults.Ok(new ReportTemplateResponse(template.FileName, template.UploadedAt, ReportFiller.Blanks));
    }

    private static async Task<NoContent> Remove(AppDbContext db, ICurrentUser currentUser, CancellationToken stop)
    {
        if (await db.ReportTemplates.SingleOrDefaultAsync(stop) is { } template)
        {
            db.ReportTemplates.Remove(template);
            db.Audit(currentUser.Id, "ReportTemplateRemoved", $"ReportTemplates/{template.Id}", template.FileName);
            await db.SaveChangesAsync(stop);
        }
        return TypedResults.NoContent();
    }
}
