namespace SchoolPortal.Api.Modules.Students;

/// <summary>The first sheet does not have the columns of the template.</summary>
public sealed record WrongPupilColumns;

/// <summary>At least one row must be corrected first.</summary>
public sealed record RowsNeedFixing;

public union PreviewStudentsOutcome(StudentUploadPreviewResponse, FileNotReadable, WrongPupilColumns, NoTerm);

public union SaveStudentsOutcome(
    StudentsSavedResponse, FileNotReadable, WrongPupilColumns, NotThePreviewedFile, RowsNeedFixing, NothingToSave,
    NoTerm);
