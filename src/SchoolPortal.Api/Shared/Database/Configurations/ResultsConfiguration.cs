using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SchoolPortal.Api.Modules.Results;

namespace SchoolPortal.Api.Shared.Database.Configurations;

public class SubjectTestConfiguration : IEntityTypeConfiguration<SubjectTest>
{
    public void Configure(EntityTypeBuilder<SubjectTest> test)
    {
        // Confirming the same upload twice must not save the scores twice.
        test.HasIndex(x => new { x.ClassId, x.TermId, x.SubjectId, x.Title }).IsUnique();
        test.ToTable(t => t.HasCheckConstraint("CK_Tests_MaxScore", "\"MaxScore\" > 0"));
    }
}

public class TestScoreConfiguration : IEntityTypeConfiguration<TestScore>
{
    public void Configure(EntityTypeBuilder<TestScore> score)
    {
        score.Property(x => x.Comment).HasMaxLength(500);
        score.HasIndex(x => new { x.TestId, x.StudentId }).IsUnique();

        // The upper limit is the test's MaxScore, which the upload code checks.
        score.ToTable(t => t.HasCheckConstraint("CK_TestScores_Score", "\"Score\" >= 0"));
    }
}

public class TermResultConfiguration : IEntityTypeConfiguration<TermResult>
{
    public void Configure(EntityTypeBuilder<TermResult> result)
    {
        result.Property(x => x.TeacherComment).HasMaxLength(1000);
        result.Property(x => x.HeadComment).HasMaxLength(1000);
        result.HasIndex(x => new { x.StudentId, x.TermId }).IsUnique();
    }
}

public class ResultLineConfiguration : IEntityTypeConfiguration<ResultLine>
{
    public void Configure(EntityTypeBuilder<ResultLine> line)
    {
        line.Property(x => x.Grade).HasMaxLength(5);
        line.HasIndex(x => new { x.TermResultId, x.SubjectId }).IsUnique();
    }
}

public class TermBehaviourConfiguration : IEntityTypeConfiguration<TermBehaviour>
{
    public void Configure(EntityTypeBuilder<TermBehaviour> behaviour)
    {
        behaviour.Property(x => x.Trait).HasMaxLength(40);
        behaviour.HasIndex(x => new { x.TermResultId, x.Trait }).IsUnique();
        behaviour.ToTable("Behaviour", t => t.HasCheckConstraint("CK_Behaviour_Rating", "\"Rating\" BETWEEN 1 AND 5"));
    }
}

public class ReportTemplateConfiguration : IEntityTypeConfiguration<ReportTemplate>
{
    public void Configure(EntityTypeBuilder<ReportTemplate> template)
    {
        template.Property(x => x.Html).HasMaxLength(1024 * 1024).HasColumnType("text");
        template.HasIndex(x => x.SchoolId).IsUnique();
    }
}
