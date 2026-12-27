using Microsoft.EntityFrameworkCore;
using UniCore.Domain.Academic;
using UniCore.Domain.Students;
using UniCore.Domain.Examinations;
namespace UniCore.Infrastructure.Persistence.Configurations;
public static class ExaminationConfiguration
{
    public static void Configure(ModelBuilder model)
    {
        model.Entity<Examination>(e => {
            e.ToTable("examinations"); e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(120).IsRequired();
            e.Property(x => x.Batch).HasMaxLength(80).IsRequired();
            e.Property(x => x.MaximumMarks).HasPrecision(8,2);
            e.Property(x => x.Revision).IsConcurrencyToken();
            e.HasOne<Course>().WithMany().HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<ExaminationMark>(e => {
            e.ToTable("examination_marks"); e.HasKey(x => x.Id);
            e.Property(x => x.Marks).HasPrecision(8,2);
            e.HasIndex(x => new { x.ExaminationId, x.StudentId }).IsUnique();
            e.HasOne<Examination>().WithMany().HasForeignKey(x => x.ExaminationId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}