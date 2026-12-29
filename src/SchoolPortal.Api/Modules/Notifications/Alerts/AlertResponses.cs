namespace SchoolPortal.Api.Modules.Notifications;

public sealed record AlertResponse(
    Guid Id, AlertType Type, string Title, string Body, Guid? StudentId, DateTimeOffset At);
