using Microsoft.EntityFrameworkCore;
using UniCore.Domain.Academic;
using UniCore.Domain.Attendance;
using UniCore.Domain.Students;
using UniCore.Domain.Teachers;

namespace UniCore.Infrastructure.Persistence.Configurations;

public static class AttendanceConfiguration
{
    public static void Configure(ModelBuilder model)
    {
        model.Entity<AttendanceSession>(e =>
        {
            e.ToTable("attendance_sessions");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            e.Property(x => x.CourseId).HasColumnName("course_id");
            e.Property(x => x.TeacherId).HasColumnName("teacher_id");
            e.Property(x => x.ClassDate).HasColumnName("class_date").HasColumnType("date");
            e.Property(x => x.Period).HasColumnName("period");
            e.Property(x => x.Notes).HasColumnName("notes").HasMaxLength(500);
            e.Property(x => x.Revision).HasColumnName("revision").IsConcurrencyToken();
            e.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
            e.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
            e.HasIndex(x => new { x.CourseId, x.ClassDate, x.Period }).IsUnique();
            e.HasOne<Course>().WithMany().HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Teacher>().WithMany().HasForeignKey(x => x.TeacherId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<AttendanceMark>(e =>
        {
            e.ToTable("attendance_marks");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            e.Property(x => x.SessionId).HasColumnName("session_id");
            e.Property(x => x.StudentId).HasColumnName("student_id");
            e.Property(x => x.Status).HasColumnName("status").HasMaxLength(10).IsRequired();
            e.HasIndex(x => new { x.SessionId, x.StudentId }).IsUnique();
            e.HasOne<AttendanceSession>().WithMany().HasForeignKey(x => x.SessionId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
