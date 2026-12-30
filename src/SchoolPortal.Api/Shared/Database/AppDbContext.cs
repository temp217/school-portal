using System.Reflection;
using Microsoft.EntityFrameworkCore;
using SchoolPortal.Api.Modules.Attendance;
using SchoolPortal.Api.Modules.Identity;
using SchoolPortal.Api.Modules.Notifications;
using SchoolPortal.Api.Modules.Results;
using SchoolPortal.Api.Modules.Schools;
using SchoolPortal.Api.Modules.Students;
using SchoolPortal.Api.Shared.Domain;
using SchoolPortal.Api.Shared.Security;

namespace SchoolPortal.Api.Shared.Database;

public class AppDbContext(DbContextOptions<AppDbContext> options, ICurrentSchool currentSchool)
    : DbContext(options)
{
    // People and logins
    public DbSet<User> Users => Set<User>();
    public DbSet<SchoolMember> SchoolMembers => Set<SchoolMember>();
    public DbSet<Invite> Invites => Set<Invite>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    // Schools and classes
    public DbSet<School> Schools => Set<School>();
    public DbSet<Term> Terms => Set<Term>();
    public DbSet<SchoolClass> Classes => Set<SchoolClass>();
    public DbSet<Subject> Subjects => Set<Subject>();
    public DbSet<ClassSubject> ClassSubjects => Set<ClassSubject>();
    public DbSet<ClassTeacher> ClassTeachers => Set<ClassTeacher>();
    public DbSet<Enrolment> Enrolments => Set<Enrolment>();

    // Pupils and parents
    public DbSet<Student> Students => Set<Student>();
    public DbSet<StudentPhoto> StudentPhotos => Set<StudentPhoto>();
    public DbSet<StudentParent> StudentParents => Set<StudentParent>();

    // Attendance
    public DbSet<GateScan> GateScans => Set<GateScan>();
    public DbSet<AttendanceRecord> Attendance => Set<AttendanceRecord>();

    public DbSet<RegisterConfirmation> RegisterConfirmations => Set<RegisterConfirmation>();

    // Tests and results
    public DbSet<ScoreUpload> ScoreUploads => Set<ScoreUpload>();
    public DbSet<SubjectTest> Tests => Set<SubjectTest>();
    public DbSet<TestScore> TestScores => Set<TestScore>();
    public DbSet<TermResult> TermResults => Set<TermResult>();
    public DbSet<ResultLine> ResultLines => Set<ResultLine>();
    public DbSet<TermBehaviour> Behaviour => Set<TermBehaviour>();
    public DbSet<ReportTemplate> ReportTemplates => Set<ReportTemplate>();

    // Notices and alerts
    public DbSet<Notice> Notices => Set<Notice>();
    public DbSet<NoticeReply> NoticeReplies => Set<NoticeReply>();
    public DbSet<Alert> Alerts => Set<Alert>();
    public DbSet<Device> Devices => Set<Device>();

    // Read again for every query, so one cached model serves every school safely.
    private Guid? CurrentSchoolId => currentSchool.SchoolId;

    protected override void ConfigureConventions(ModelConfigurationBuilder conventions)
    {
        // Saved as words ("Absent"), so the tables can be read and reordering an enum is safe.
        conventions.Properties<Enum>().HaveConversion<string>().HaveMaxLength(20);
        conventions.Properties<string>().HaveMaxLength(200);
        conventions.Properties<decimal>().HavePrecision(6, 2);
    }

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        var addFilter = typeof(AppDbContext)
            .GetMethod(nameof(AddSchoolFilter), BindingFlags.Instance | BindingFlags.NonPublic)!;

        foreach (var entity in model.Model.GetEntityTypes().ToList())
        {
            if (typeof(SchoolEntity).IsAssignableFrom(entity.ClrType))
                addFilter.MakeGenericMethod(entity.ClrType).Invoke(this, [model]);

            // Deleting a pupil must never silently wipe their scores and attendance.
            foreach (var key in entity.GetForeignKeys())
                key.DeleteBehavior = DeleteBehavior.Restrict;
        }
    }

    // With no current school this matches nothing, so a mistake shows no data instead of everyone's.
    private void AddSchoolFilter<T>(ModelBuilder model) where T : SchoolEntity =>
        model.Entity<T>().HasQueryFilter(row => row.SchoolId == CurrentSchoolId);

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        PrepareChanges();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        PrepareChanges();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void PrepareChanges()
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var entry in ChangeTracker.Entries<Entity>())
        {
            if (entry.State == EntityState.Added)
                entry.Entity.CreatedAt = now;

            if (entry.Entity is SchoolEntity row
                && entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
                CheckSchool(row, entry.State == EntityState.Added);
        }
    }

    private void CheckSchool(SchoolEntity row, bool isNew)
    {
        // A new row can carry the School object instead of its id.
        if (isNew && row.SchoolId == Guid.Empty)
            row.SchoolId = row.School?.Id ?? CurrentSchoolId ?? Guid.Empty;

        if (row.SchoolId == Guid.Empty)
            throw new InvalidOperationException($"{row.GetType().Name} has no school.");

        // Setup and background jobs run with no current school, and must set SchoolId themselves.
        if (CurrentSchoolId is { } current && row.SchoolId != current)
            throw new InvalidOperationException($"{row.GetType().Name} belongs to another school.");
    }
}
