using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SchoolPortal.Api.Modules.Schools;

namespace SchoolPortal.Api.Shared.Database.Configurations;

public class SchoolConfiguration : IEntityTypeConfiguration<School>
{
    public void Configure(EntityTypeBuilder<School> school)
    {
        school.Property(x => x.JoinCode).HasMaxLength(12);
        school.HasIndex(x => x.JoinCode).IsUnique();
        school.Property(x => x.FileFolder).HasMaxLength(80);
        school.Property(x => x.LogoKey).HasMaxLength(300);
        school.ComplexProperty(x => x.Theme, theme => theme.ToJson());
        school.ComplexProperty(x => x.Grading, grading => grading.ToJson());
    }
}

public class TermConfiguration : IEntityTypeConfiguration<Term>
{
    public void Configure(EntityTypeBuilder<Term> term)
    {
        term.Property(x => x.Session).HasMaxLength(9);
        term.HasIndex(x => new { x.SchoolId, x.Session, x.Name }).IsUnique();

        // A school can have only one current term.
        term.HasIndex(x => x.SchoolId).IsUnique()
            .HasFilter("\"IsCurrent\"").HasDatabaseName("IX_Terms_OneCurrentPerSchool");
        term.ToTable(t => t.HasCheckConstraint("CK_Terms_Dates", "\"EndsOn\" > \"StartsOn\""));
    }
}

public class SchoolClassConfiguration : IEntityTypeConfiguration<SchoolClass>
{
    public void Configure(EntityTypeBuilder<SchoolClass> schoolClass)
    {
        schoolClass.Property(x => x.Arm).HasMaxLength(20);
        schoolClass.HasIndex(x => new { x.SchoolId, x.Name, x.Arm }).IsUnique();
    }
}

public class SubjectConfiguration : IEntityTypeConfiguration<Subject>
{
    public void Configure(EntityTypeBuilder<Subject> subject)
    {
        // Excel does not allow a sheet name longer than 31 characters.
        subject.Property(x => x.Name).HasMaxLength(31);
        subject.HasIndex(x => new { x.SchoolId, x.Name }).IsUnique();
    }
}

public class ClassSubjectConfiguration : IEntityTypeConfiguration<ClassSubject>
{
    public void Configure(EntityTypeBuilder<ClassSubject> subject) =>
        subject.HasIndex(x => new { x.ClassId, x.SubjectId }).IsUnique();
}

public class ClassTeacherConfiguration : IEntityTypeConfiguration<ClassTeacher>
{
    public void Configure(EntityTypeBuilder<ClassTeacher> teacher) =>
        // An empty subject counts as a value here, so a class teacher cannot be added twice in a term.
        teacher.HasIndex(x => new { x.ClassId, x.TermId, x.TeacherId, x.SubjectId })
            .IsUnique().AreNullsDistinct(false);
}

public class EnrolmentConfiguration : IEntityTypeConfiguration<Enrolment>
{
    public void Configure(EntityTypeBuilder<Enrolment> enrolment) =>
        // One class per pupil per term.
        enrolment.HasIndex(x => new { x.StudentId, x.TermId }).IsUnique();
}
