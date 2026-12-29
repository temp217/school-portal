namespace SchoolPortal.Api.Modules.Identity;

public sealed record InviteAccepted(SessionResponse Session);

/// <summary>Wrong code or phone, already used, cancelled or expired. The caller is not told which.</summary>
public sealed record InviteNotValid;

/// <summary>The phone number already has a login, and this is not its password.</summary>
public sealed record WrongPassword;

/// <summary>A teacher can work in one school only.</summary>
public sealed record TeachesElsewhere;

/// <summary>Everything that can happen. A new case will not build until the endpoint handles it.</summary>
public union AcceptInviteOutcome(InviteAccepted, InviteNotValid, WrongPassword, TeachesElsewhere);
