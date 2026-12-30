namespace SchoolPortal.Api.Modules.Students;

public enum PupilProblem
{
    MissingAdmissionNo, AdmissionNoTooLong, MissingFirstName, MissingLastName, NameTooLong, WrongGender,
    WrongDateOfBirth, RepeatedAdmissionNo, AdmissionNoUsedByAnother
}

/// <summary>
/// Nothing is saved yet. When CanSave is true, send the same file again with ConfirmCode. One row with a problem
/// stops the whole file, so a class is never half saved.
/// </summary>
public sealed record StudentUploadPreviewResponse(
    string ConfirmCode, bool CanSave, int PupilsToAdd, int AlreadyAdded, int RowsWithProblems,
    IReadOnlyList<PupilRow> Rows);

/// <summary>AlreadyAdded means this pupil is in the school already. The row is skipped and nothing is changed.</summary>
public sealed record PupilRow(
    int Row, string AdmissionNo, string FirstName, string LastName, Gender? Gender, DateOnly? DateOfBirth,
    bool AlreadyAdded, IReadOnlyList<PupilProblem> Problems);

public sealed record StudentsSavedResponse(int PupilsAdded, int AlreadyAdded);
