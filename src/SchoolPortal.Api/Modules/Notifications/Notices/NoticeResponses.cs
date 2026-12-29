namespace SchoolPortal.Api.Modules.Notifications;

public sealed record NoticeResponse(
    Guid Id, string Title, string Body, Guid? ClassId, bool NeedsReply, string SentBy, DateTimeOffset SentAt,
    IReadOnlyList<MyReplyResponse> MyReplies);

public sealed record MyReplyResponse(Guid StudentId, bool Answer);

public sealed record NoticeReplyResponse(
    Guid StudentId, string StudentName, string ParentName, bool Answer);
