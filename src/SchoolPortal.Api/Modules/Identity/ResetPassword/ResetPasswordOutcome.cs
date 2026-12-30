namespace SchoolPortal.Api.Modules.Identity;

/// <summary>The same login opens another school, which this school may not open.</summary>
public sealed record InAnotherSchool;

/// <summary>A teacher tried to reset somebody who also works in the school.</summary>
public sealed record WorksHere;

/// <summary>Only the platform owner resets a proprietor.</summary>
public sealed record OwnsTheSchool;

public union ResetPasswordOutcome(TemporaryPasswordResponse, InAnotherSchool, WorksHere, OwnsTheSchool);
