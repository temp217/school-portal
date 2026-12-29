namespace SchoolPortal.Api.Modules.Notifications;

public static class DeviceEndpoints
{
    public static void MapDevices(this IEndpointRouteBuilder app)
    {
        var devices = app.MapGroup("/devices").WithTags("Alerts");
        devices.MapPost("/", Add).RequireAuthorization().WithSummary("Get push alerts on this phone");
        devices.MapDelete("/{deviceId:guid}", Remove).RequireAuthorization()
            .WithSummary("Stop push alerts on this phone. Call it before logging out");
    }

    // Devices has no school filter, so every query here must use the logged-in person's id.
    private static async Task<Ok<DeviceResponse>> Add(
        AddDeviceRequest request, AppDbContext db, ICurrentUser currentUser, CancellationToken stop)
    {
        var device = await db.Devices.SingleOrDefaultAsync(row => row.PushToken == request.PushToken, stop);
        if (device is null)
            db.Devices.Add(device = new Device { PushToken = request.PushToken });
        // The same phone with a new person: the last person must stop getting alerts on it.
        device.UserId = currentUser.Id;
        device.Platform = request.Platform;
        await db.SaveChangesAsync(stop);
        return TypedResults.Ok(new DeviceResponse(device.Id, device.Platform));
    }

    private static async Task<Results<NoContent, NotFound>> Remove(
        Guid deviceId, AppDbContext db, ICurrentUser currentUser, CancellationToken stop) =>
        await db.Devices.Where(row => row.Id == deviceId && row.UserId == currentUser.Id)
            .ExecuteDeleteAsync(stop) == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
}
