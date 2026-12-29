namespace SchoolPortal.Api.Modules.Results;

/// <summary>Works out the results of one class for the current term.</summary>
public sealed class ClassResultsService(AppDbContext db)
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
        var scores = await db.TestScores.AsNoTracking()
            .Where(row => row.Test.ClassId == classId && row.Test.TermId == termId)
            .Select(row => new { row.StudentId, row.Test.SubjectId, row.Score, row.Test.MaxScore }).ToListAsync(stop);
        // A subject counts for the class as soon as one pupil has a test or an exam score in it.
        var subjects = scores.Select(row => row.SubjectId)
            .Concat(results.SelectMany(row => row.Lines).Select(line => line.SubjectId)).Distinct().ToList();
        var bySubject = scores.ToLookup(row => (row.StudentId, row.SubjectId));

        foreach (var result in results)
        {
            foreach (var subjectId in subjects)
            {
                var line = result.Lines.Find(row => row.SubjectId == subjectId);
                if (line is null)
                    AddLine(result, line = new ResultLine { SubjectId = subjectId, Grade = "" });

                var tests = bySubject[(result.StudentId, subjectId)].ToList();
                line.TestTotal = tests.Count == 0 ? 0 : Math.Round(
                    tests.Sum(row => row.Score) / tests.Sum(row => row.MaxScore) * GradeScale.TestPart,
                    2, MidpointRounding.AwayFromZero);
                line.Grade = line.ExamScore is { } exam ? GradeScale.For(line.TestTotal + exam) : "";
            }
            var done = result.Lines.Where(line => line.ExamScore is not null).ToList();
            result.Average = done.Count == 0 ? 0 : Math.Round(
                done.Average(line => line.TestTotal + line.ExamScore!.Value), 2, MidpointRounding.AwayFromZero);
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
