namespace SchoolPortal.Api.Modules.Results;

/// <summary>Works out the results of one class for the current term.</summary>
public sealed class ClassResultsService(AppDbContext db, GradingService grading)
{
    public const string Locked = "The head has approved these results. The head must reopen them first.";

    /// <summary>
    /// Makes changes to one class's results wait for each other, so a score cannot slip in while the
    /// head is approving. Call it inside a transaction.
    /// </summary>
    public Task Lock(Guid classId, CancellationToken stop) =>
        db.Database.ExecuteSqlAsync($"""SELECT 1 FROM "Classes" WHERE "Id" = {classId} FOR UPDATE""", stop);

    /// <summary>The result of every pupil in the class, with new empty ones added where needed.</summary>
    public async Task<List<TermResult>> LoadAll(Guid classId, Guid termId, CancellationToken stop)
    {
        var ids = await db.PupilsIn(classId, termId).Select(pupil => pupil.Id).ToListAsync(stop);
        var results = await db.TermResults.Include(row => row.Lines).Include(row => row.Student)
            .Where(row => row.TermId == termId && ids.Contains(row.StudentId)).ToListAsync(stop);
        foreach (var id in ids.Except(results.Select(row => row.StudentId)).ToList())
        {
            var result = new TermResult { StudentId = id, TermId = termId };
            db.TermResults.Add(result);
            results.Add(result);
        }
        return results;
    }

    /// <summary>
    /// Fills in totals, grades and averages. A test the child has no score for is left out, so a sick
    /// child is not given zero.
    /// </summary>
    public async Task Calculate(Guid classId, Guid termId, List<TermResult> results, CancellationToken stop)
    {
        var scale = await grading.Get(stop);
        var scores = await db.TestScores.AsNoTracking()
            .Where(row => row.Test.ClassId == classId && row.Test.TermId == termId)
            .Select(row => new { row.StudentId, row.Test.SubjectId, row.Score, row.Test.MaxScore }).ToListAsync(stop);
        // A pupil who changed class can bring lines of subjects that this class does not do. One without an
        // exam score is only a test total that was worked out, and nobody here could finish it.
        var classSubjects = await db.SubjectsIn(classId).Select(subject => subject.Id).ToListAsync(stop);
        foreach (var result in results)
            foreach (var line in result.Lines.Where(line => line.ExamScore is null
                && !classSubjects.Contains(line.SubjectId)).ToList())
            {
                result.Lines.Remove(line);
                db.ResultLines.Remove(line);
            }

        // A subject counts for the class as soon as one pupil has a test or an exam score in it.
        var subjects = scores.Select(row => row.SubjectId)
            .Concat(results.SelectMany(row => row.Lines).Select(line => line.SubjectId))
            .Distinct().Where(classSubjects.Contains).ToList();
        var bySubject = scores.ToLookup(row => (row.StudentId, row.SubjectId));

        foreach (var result in results)
        {
            result.TestPart = scale.TestPart;
            foreach (var subjectId in subjects)
            {
                var line = result.Lines.Find(row => row.SubjectId == subjectId);
                if (line is null)
                    AddLine(result, line = new ResultLine { SubjectId = subjectId, Grade = "" });

                line.TestTotal = scale.TestTotal(
                    [.. bySubject[(result.StudentId, subjectId)].Select(row => (row.Score, row.MaxScore))]);
                line.Grade = line.ExamScore is { } exam ? scale.For(line.TestTotal + exam) : "";
            }
            var done = result.Lines.Where(line => line.ExamScore is not null).ToList();
            result.Average = done.Count == 0 ? 0 : Math.Round(
                done.Average(line => line.TestTotal + line.ExamScore!.Value), 2, MidpointRounding.AwayFromZero);
        }
    }

    /// <summary>
    /// Works out again the results of this term that the head has not approved, class by class. The caller has
    /// locked every class.
    /// </summary>
    public async Task CalculateDrafts(CancellationToken stop)
    {
        if (await db.CurrentTermId(stop) is not { } termId)
            return;
        var classIds = await db.Enrolments.Where(row => row.TermId == termId
                && db.TermResults.Any(result => result.TermId == termId && result.StudentId == row.StudentId))
            .Select(row => row.ClassId).Distinct().ToListAsync(stop);
        foreach (var classId in classIds)
        {
            var results = await LoadAll(classId, termId, stop);
            if (results.All(row => row.ApprovedAt is null))
                await Calculate(classId, termId, results, stop);
        }
    }

    /// <summary>
    /// Saves exam scores and works out the results again. The caller has checked the subjects, and that notes come
    /// from the class teacher.
    /// </summary>
    public async Task<SetExamScoresOutcome> SetExamScores(
        Guid classId, Guid termId, IReadOnlyList<ExamScore> scores, Guid userId, CancellationToken stop,
        IReadOnlyList<PupilNote>? notes = null)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(stop);
        await Lock(classId, stop);
        var results = (await LoadAll(classId, termId, stop)).ToDictionary(row => row.StudentId);
        notes ??= [];
        if (scores.Select(entry => entry.StudentId).Concat(notes.Select(note => note.StudentId)).Any(id => !results.ContainsKey(id)))
            return new PupilNotInClass();
        if (results.Values.Any(row => row.ApprovedAt is not null))
            return new ResultsLocked();
        var highest = (await grading.Get(stop)).ExamPart;
        if (scores.Any(entry => entry.Score > highest))
            return new ScoreAboveMaximum(highest);

        foreach (var entry in scores)
        {
            var result = results[entry.StudentId];
            var line = result.Lines.Find(row => row.SubjectId == entry.SubjectId);
            if (line is null)
                AddLine(result, line = new ResultLine { SubjectId = entry.SubjectId, Grade = "" });
            if (line.ExamScore == entry.Score)
                continue;
            db.Audit(userId, "ExamScoreChanged", $"ResultLines/{line.Id}",
                $"{(line.ExamScore is { } old ? $"{old:0.##}" : "none")} -> {entry.Score:0.##}");
            line.ExamScore = entry.Score;
        }
        await SaveNotes(notes, results, userId, stop);
        // Totals and grades must never be older than the scores they come from.
        await Calculate(classId, termId, [.. results.Values], stop);
        await db.SaveChangesAsync(stop);
        await transaction.CommitAsync(stop);
        return new ExamScoresSet();
    }

    private async Task SaveNotes(
        IReadOnlyList<PupilNote> notes, Dictionary<Guid, TermResult> results, Guid userId, CancellationToken stop)
    {
        var ids = notes.Select(note => results[note.StudentId].Id).ToList();
        var saved = await db.Behaviour.Where(row => ids.Contains(row.TermResultId))
            .ToDictionaryAsync(row => (row.TermResultId, row.Trait), stop);
        foreach (var note in notes)
        {
            var result = results[note.StudentId];
            if (note.Comment is not null && note.Comment != result.TeacherComment)
            {
                result.TeacherComment = note.Comment;
                db.Audit(userId, "TeacherCommentChanged", $"TermResults/{result.Id}");
            }
            foreach (var (trait, rating) in note.Ratings)
            {
                saved.TryGetValue((result.Id, trait), out var row);
                if (row?.Rating == rating)
                    continue;
                db.Audit(userId, "BehaviourChanged", $"TermResults/{result.Id}",
                    $"{trait}: {row?.Rating.ToString() ?? "none"} -> {rating}");
                if (row is null)
                    db.Behaviour.Add(row = new TermBehaviour { TermResultId = result.Id, Trait = trait });
                row.Rating = rating;
            }
        }
    }

    /// <summary>
    /// Adds through the DbSet. Our ids are made in C#, so EF would take a line added only to the
    /// list of a saved result for an existing row, and try to update it.
    /// </summary>
    public void AddLine(TermResult result, ResultLine line)
    {
        line.TermResultId = result.Id;
        db.ResultLines.Add(line);
        if (!result.Lines.Contains(line))
            result.Lines.Add(line);
    }
}
