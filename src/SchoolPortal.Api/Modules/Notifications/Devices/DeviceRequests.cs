namespace SchoolPortal.Api.Modules.Notifications;

public sealed record AddDeviceRequest
{
    [Required, StringLength(500)]
    public required string PushToken { get; init; }

    public required DevicePlatform Platform { get; init; }
}
