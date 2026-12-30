namespace SchoolPortal.Api.Modules.Results;

public sealed record ScoresSaved(ScoresSavedResponse Response);

/// <summary>Not an Excel file, or too big.</summary>
public sealed record FileNotReadable;

/// <summary>The file, title or maximum is not what the teacher saw in the preview.</summary>
public sealed record NotThePreviewedFile;

public sealed record NothingToSave;

/// <summary>The school has no current term.</summary>
public sealed record NoTerm;

public union SaveScoresOutcome(ScoresSaved, FileNotReadable, NotThePreviewedFile, NothingToSave, NoTerm);

public union SaveExamFileOutcome(
    ExamFileSavedResponse, FileNotReadable, NotThePreviewedFile, NothingToSave, NoTerm, PupilNotInClass, ResultsLocked,
    ScoreAboveMaximum);

public union PreviewScoresOutcome(ScorePreviewResponse, FileNotReadable, NoTerm);
