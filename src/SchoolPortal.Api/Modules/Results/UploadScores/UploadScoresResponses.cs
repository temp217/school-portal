namespace SchoolPortal.Api.Modules.Results;

public enum SheetProblem { UnknownSubject, NotYourSubject, AlreadySaved, RepeatedSubject, WrongColumns }

public enum RowProblem
{
    UnknownName, RepeatedName, MissingScore, NotANumber, BelowZero, AboveMaximum, CommentTooLong
}

/// <summary>
/// Nothing is saved yet. To save, send the same file, title and maximum again with ConfirmCode.
/// Sheets and rows with a problem will be skipped.
/// </summary>
public sealed record ScorePreviewResponse(
    string ConfirmCode, int RowsToSave, int RowsToSkip, IReadOnlyList<SheetPreview> Sheets,
    IReadOnlyList<MissingPupil> MissingPupils);

/// <summary>A sheet with a problem is skipped, so its rows are not read.</summary>
public sealed record SheetPreview(
    string SheetName, Guid? SubjectId, SheetProblem? Problem, IReadOnlyList<RowPreview> Rows);

public sealed record RowPreview(
    int Row, string Name, Guid? StudentId, decimal? Score, string? Comment, RowProblem? Problem);

/// <summary>A pupil in the class who has no row at all on this sheet.</summary>
public sealed record MissingPupil(string SheetName, Guid StudentId, string StudentName);

public sealed record ScoresSavedResponse(Guid UploadId, int RowsSaved, int RowsSkipped);

public sealed record ExamFileSavedResponse(int RowsSaved, int RowsSkipped);
