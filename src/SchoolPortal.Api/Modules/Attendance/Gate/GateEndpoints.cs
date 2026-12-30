namespace SchoolPortal.Api.Modules.Attendance;

public static class GateEndpoints
{
    private static readonly TimeSpan RepeatWindow = TimeSpan.FromMinutes(2);

    public static void MapGate(this IEndpointRouteBuilder app)
    {
        var gate = app.MapGroup("/gate/scans").WithTags("Gate");
        gate.MapPost("/", Scan).RequireAuthorization(Policies.Gate)
            .WithSummary("Record a child coming in or going out. Alerts the parents");
        gate.MapGet("/", List).RequireAuthorization(Policies.Staff)
            .WithSummary("Every scan on one day. Today if no date is given");
    }

    private static async Task<Results<Ok<ScanResponse>, ProblemHttpResult>> Scan(
        ScanRequest request, AppDbContext db, AlertWriter alerts, ICurrentUser currentUser, SchoolClock clock,
        CancellationToken stop)
    {
        // The row is locked, so a card read twice at once gives one scan and one alert.
        await using var transaction = await db.Database.BeginTransactionAsync(stop);
        var student = await db.Students.SingleOrDefaultAsync(
            row => row.CardCode == request.CardCode && row.Status == StudentStatus.Active, stop);
        if (student is null)
            return Problems.BadRequest("This card is not known in this school.");
        await db.Database.ExecuteSqlAsync($"""SELECT 1 FROM "Students" WHERE "Id" = {student.Id} FOR UPDATE""", stop);

        var name = $"{student.FirstName} {student.LastName}";
        var className = await db.Enrolments.Where(row => row.StudentId == student.Id && row.Term.IsCurrent)
            .Select(row => row.Class.Name + (row.Class.Arm == "" ? "" : " " + row.Class.Arm)).SingleOrDefaultAsync(stop);

        var last = await db.GateScans.Where(row => row.StudentId == student.Id)
            .OrderByDescending(row => row.ScannedAt).FirstOrDefaultAsync(stop);
        if (last is not null && last.Direction == request.Direction && clock.Now - last.ScannedAt < RepeatWindow)
            return TypedResults.Ok(new ScanResponse(
                last.Id, student.Id, name, className, last.Direction, last.ScannedAt, true));

        var scan = new GateScan
        {
            StudentId = student.Id, Direction = request.Direction, ScannedAt = clock.Now, ScannedById = currentUser.Id
        };
        db.GateScans.Add(scan);

        var time = SchoolClock.ToLagos(scan.ScannedAt).ToString("h:mm tt", System.Globalization.CultureInfo.InvariantCulture);
        var (type, title, verb) = request.Direction == ScanDirection.In
            ? (AlertType.Arrival, "Arrived at school", "arrived at")
            : (AlertType.Departure, "Left school", "left");
        await alerts.AddForChildren([student.Id], type, title, _ => $"{name} {verb} school at {time}.", stop);

        await db.SaveChangesAsync(stop);
        await transaction.CommitAsync(stop);
        return TypedResults.Ok(new ScanResponse(
            scan.Id, student.Id, name, className, scan.Direction, scan.ScannedAt, false));
    }

    private static async Task<Ok<List<ScanResponse>>> List(
        AppDbContext db, SchoolClock clock, SchoolAccess access, ICurrentUser currentUser,
        CancellationToken stop, DateOnly? date = null)
    {
        // A teacher sees only the classes they teach.
        var seesAll = await access.HasRole([.. SchoolAccess.Office, SchoolRole.Gate]);
        var (from, until) = SchoolClock.DayInUtc(date ?? clock.Today);
        return TypedResults.Ok(await db.GateScans
            .Where(row => row.ScannedAt >= from && row.ScannedAt < until && (seesAll || row.Student.Enrolments.Any(
                place => place.Term.IsCurrent && place.Class.Teachers.Any(t => t.Term.IsCurrent && t.TeacherId == currentUser.Id))))
            .OrderByDescending(row => row.ScannedAt)
            .Select(row => new ScanResponse(row.Id, row.StudentId, row.Student.FirstName + " " + row.Student.LastName,
                row.Student.Enrolments.Where(place => place.Term.IsCurrent).Select(place => place.Class.Name
                    + (place.Class.Arm == "" ? "" : " " + place.Class.Arm)).FirstOrDefault(),
                row.Direction, row.ScannedAt, false))
            .ToListAsync(stop));
    }
}
