namespace SchoolPortal.Api.Modules.Notifications;

public sealed record SendNoticeRequest
{
    [Required, StringLength(200)]
    public required string Title { get; init; }

    [Required, StringLength(4000)]
    public required string Body { get; init; }

    /// <summary>Leave it out for the whole school, which teachers cannot do.</summary>
    [ExistsInSchool<SchoolClass>]
    public Guid? ClassId { get; init; }

    /// <summary>Ask parents for a yes or no, for each child.</summary>
    public bool NeedsReply { get; init; }
}

public sealed record ReplyRequest
{
    [ExistsInSchool<Student>]
    public required Guid StudentId { get; init; }

    public required bool Answer { get; init; }
}
