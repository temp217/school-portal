namespace SchoolPortal.Api.Modules.Results;

/// <summary>A complete page. The app turns it into a PDF.</summary>
public sealed record ReportCardResponse(string FileName, string Html);

/// <summary>FileName is empty while the school uses our sample.</summary>
public sealed record ReportTemplateResponse(
    string? FileName, DateTimeOffset? UploadedAt, IReadOnlyList<ReportBlank> Blanks);
