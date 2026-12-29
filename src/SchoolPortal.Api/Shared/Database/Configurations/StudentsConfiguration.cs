using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SchoolPortal.Api.Modules.Students;

namespace SchoolPortal.Api.Shared.Database.Configurations;

public class StudentConfiguration : IEntityTypeConfiguration<Student>
{
    public void Configure(EntityTypeBuilder<Student> student)
    {
        student.Property(x => x.AdmissionNo).HasMaxLength(40);
        student.Property(x => x.CardCode).HasMaxLength(64);
        student.HasIndex(x => new { x.SchoolId, x.AdmissionNo }).IsUnique();
        student.HasIndex(x => new { x.SchoolId, x.CardCode }).IsUnique();

        // Students and photos point at each other in two ways, so EF needs both spelled out.
        student.HasMany(x => x.Photos).WithOne(x => x.Student).HasForeignKey(x => x.StudentId);
        student.HasOne(x => x.MainPhoto).WithMany().HasForeignKey(x => x.MainPhotoId);
    }
}

public class StudentPhotoConfiguration : IEntityTypeConfiguration<StudentPhoto>
{
    public void Configure(EntityTypeBuilder<StudentPhoto> photo) =>
        photo.Property(x => x.FileKey).HasMaxLength(300);
}

public class StudentParentConfiguration : IEntityTypeConfiguration<StudentParent>
{
    public void Configure(EntityTypeBuilder<StudentParent> link)
    {
        link.HasIndex(x => new { x.StudentId, x.ParentId }).IsUnique();
        link.HasIndex(x => x.ParentId);
    }
}
