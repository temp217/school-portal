namespace SchoolPortal.Api.Modules.Attendance;

public static class RegisterEndpoints
{
    public static void MapRegister(this IEndpointRouteBuilder app)
    {
        var tagged = app.MapGroup("").WithTags("Attendance");
        tagged.MapGet("/classes/{classId:guid}/register", Get).RequireAuthorization(Policies.ClassViewer)
            .WithSummary("The register for one day. Today if no date is given");
        tagged.MapPut("/classes/{classId:guid}/register", Save).RequireAuthorization(Policies.ClassTeacher)
            .WithSummary("Mark pupils. No alerts go out until the register is confirmed");
        tagged.MapPost("/classes/{classId:guid}/register/confirm", Confirm)
            .RequireAuthorization(Policies.ClassTeacher)
            .WithSummary("Confirm the register. Alerts the parents of absent children");
        tagged.MapGet("/students/{studentId:guid}/attendance", ForChild).RequireAuthorization(Policies.ChildViewer)
            .WithSummary("One child's confirmed attendance. The last 30 days if no dates are given");
    }

    private static async Task<Ok<RegisterResponse>> Get(
        Guid classId, AppDbContext db, SchoolClock clock, CancellationToken stop, DateOnly? date = null)
    {
        var day = date ?? clock.Today;
        var (from, until) = SchoolClock.DayInUtc(day);
        var termId = await db.CurrentTermId(stop) ?? Guid.Empty;
        var pupils = await db.PupilsIn(classId, termId)
            .Select(pupil => new
            {
                pupil.Id, Name = pupil.FirstName + " " + pupil.LastName,
                Mark = db.Attendance.Where(row => row.StudentId == pupil.Id && row.Date == day)
                    .Select(row => new { row.Status, row.Reason }).FirstOrDefault(),
                FirstScanIn = db.GateScans.Where(row => row.StudentId == pupil.Id
                    && row.Direction == ScanDirection.In && row.ScannedAt >= from && row.ScannedAt < until)
                    .Min(row => (DateTimeOffset?)row.ScannedAt)
            }).ToListAsync(stop);
        var confirmedAt = await db.RegisterConfirmations
            .Where(row => row.ClassId == classId && row.Date == day)
            .Select(row => (DateTimeOffset?)row.ConfirmedAt).SingleOrDefaultAsync(stop);

        return TypedResults.Ok(new RegisterResponse(day, confirmedAt, [.. pupils.Select(pupil =>
            new RegisterRowResponse(pupil.Id, pupil.Name, pupil.Mark?.Status, pupil.Mark?.Reason, pupil.FirstScanIn))]));
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> Save(
        Guid classId, SaveRegisterRequest request, AppDbContext db, AlertWriter alerts, ICurrentUser currentUser,
        SchoolClock clock, CancellationToken stop)
    {
        if (request.Date > clock.Today)
            return Problems.BadRequest("This day has not come yet.");
        if (request.Marks.DistinctBy(mark => mark.StudentId).Count() != request.Marks.Count)
            return Problems.BadRequest("A pupil is in the list twice.");
        if (await db.CurrentTermId(stop) is not { } termId)
            return Problems.Conflict(Problems.NoCurrentTerm);

        var pupils = await db.PupilsIn(classId, termId)
            .ToDictionaryAsync(pupil => pupil.Id, pupil => $"{pupil.FirstName} {pupil.LastName}", stop);
        if (request.Marks.Any(mark => !pupils.ContainsKey(mark.StudentId)))
            return Problems.BadRequest("One or more of these pupils is not in this class.");

        await using var transaction = await db.Database.BeginTransactionAsync(stop);
        await LockRegister(db, classId, stop);
        var ids = pupils.Keys.ToList();
        var existing = await db.Attendance.Where(row => row.Date == request.Date && ids.Contains(row.StudentId))
            .ToDictionaryAsync(row => row.StudentId, stop);

        var newlyAbsent = new List<Guid>();
        foreach (var mark in request.Marks)
        {
            var record = existing.GetValueOrDefault(mark.StudentId);
            if (mark.Status == AttendanceStatus.Absent && record?.Status != AttendanceStatus.Absent)
                newlyAbsent.Add(mark.StudentId);
            if (record is null)
                db.Attendance.Add(record = new AttendanceRecord { StudentId = mark.StudentId, Date = request.Date });
            record.ClassId = classId;
            record.Status = mark.Status;
            record.Reason = mark.Reason;
            record.MarkedById = currentUser.Id;
        }

        // A correction after confirming: the parents of a child who turns out to be absent must know.
        if (newlyAbsent.Count > 0 && await db.RegisterConfirmations.AnyAsync(
            row => row.ClassId == classId && row.Date == request.Date, stop))
            await AlertAbsence(alerts, newlyAbsent, pupils, request.Date, stop);

        await db.SaveChangesAsync(stop);
        await transaction.CommitAsync(stop);
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> Confirm(
        Guid classId, ConfirmRegisterRequest request, AppDbContext db, AlertWriter alerts,
        ICurrentUser currentUser, SchoolClock clock, CancellationToken stop)
    {
        if (await db.CurrentTermId(stop) is not { } termId)
            return Problems.Conflict(Problems.NoCurrentTerm);

        await using var transaction = await db.Database.BeginTransactionAsync(stop);
        await LockRegister(db, classId, stop);
        if (await db.RegisterConfirmations.AnyAsync(
            row => row.ClassId == classId && row.Date == request.Date, stop))
            return Problems.Conflict("This register was already confirmed.");

        var pupils = await db.PupilsIn(classId, termId)
            .ToDictionaryAsync(pupil => pupil.Id, pupil => $"{pupil.FirstName} {pupil.LastName}", stop);
        var ids = pupils.Keys.ToList();
        var marks = await db.Attendance.Where(row => row.Date == request.Date && ids.Contains(row.StudentId))
            .Select(row => new { row.StudentId, row.Status }).ToListAsync(stop);
        if (pupils.Count == 0 || marks.Count != pupils.Count)
            return Problems.Conflict($"Mark every pupil first. {pupils.Count - marks.Count} are not marked.");

        db.RegisterConfirmations.Add(new RegisterConfirmation
        {
            ClassId = classId, Date = request.Date, ConfirmedAt = clock.Now, ConfirmedById = currentUser.Id
        });
        var absent = marks.Where(row => row.Status == AttendanceStatus.Absent).Select(row => row.StudentId).ToList();
        await AlertAbsence(alerts, absent, pupils, request.Date, stop);
        await db.SaveChangesAsync(stop);
        await transaction.CommitAsync(stop);
        return TypedResults.NoContent();
    }

    private static async Task<Ok<List<AttendanceDayResponse>>> ForChild(
        Guid studentId, AppDbContext db, SchoolClock clock, CancellationToken stop,
        DateOnly? from = null, DateOnly? to = null)
    {
        var last = to ?? clock.Today;
        var first = from ?? last.AddDays(-30);
        return TypedResults.Ok(await db.Attendance
            .Where(row => row.StudentId == studentId && row.Date >= first && row.Date <= last
                && db.RegisterConfirmations.Any(done => done.ClassId == row.ClassId && done.Date == row.Date))
            .OrderByDescending(row => row.Date).Take(400)
            .Select(row => new AttendanceDayResponse(row.Date, row.Status, row.Reason)).ToListAsync(stop));
    }

    // Saving and confirming at the same moment could otherwise miss an absence alert or send it twice.
    private static Task LockRegister(AppDbContext db, Guid classId, CancellationToken stop) =>
        db.Database.ExecuteSqlAsync($"""SELECT 1 FROM "Classes" WHERE "Id" = {classId} FOR UPDATE""", stop);

    private static Task AlertAbsence(
        AlertWriter alerts, List<Guid> absent, Dictionary<Guid, string> names, DateOnly date, CancellationToken stop) =>
        alerts.AddForChildren(absent, AlertType.Absence, "Absent from school",
            id => $"{names[id]} was marked absent on {date:d MMM yyyy}.", stop);
}
