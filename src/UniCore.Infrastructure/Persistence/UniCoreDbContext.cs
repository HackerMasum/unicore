using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using UniCore.Domain.Students;
using UniCore.Infrastructure.Identity;
using UniCore.Infrastructure.Persistence.Configurations;

namespace UniCore.Infrastructure.Persistence;

public sealed class UniCoreDbContext(
    DbContextOptions<UniCoreDbContext> options)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<Student> Students => Set<Student>();

    public DbSet<StudentPhoto> StudentPhotos => Set<StudentPhoto>();

    public DbSet<RefreshToken> RefreshTokens =>
        Set<RefreshToken>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<ApplicationUser>()
            .HasIndex(user => user.NormalizedEmail)
            .IsUnique()
            .HasDatabaseName("EmailIndex");

        modelBuilder.ApplyConfiguration(new StudentConfiguration());
        modelBuilder.ApplyConfiguration(new StudentPhotoConfiguration());
        AcademicConfiguration.Configure(modelBuilder);
        TeacherConfiguration.Configure(modelBuilder);
        modelBuilder.Entity<TeacherAccountLink>(e =>
        {
            e.ToTable("teacher_account_links");
            e.HasKey(x => x.UserId);
            e.Property(x => x.UserId).ValueGeneratedNever();
            e.HasIndex(x => x.TeacherId).IsUnique();
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.LinkedBy).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<UniCore.Domain.Teachers.Teacher>().WithMany().HasForeignKey(x => x.TeacherId).OnDelete(DeleteBehavior.Restrict);
        });
        AttendanceConfiguration.Configure(modelBuilder);
        ExaminationConfiguration.Configure(modelBuilder);
        GradingConfiguration.Configure(modelBuilder);
        FeeConfiguration.Configure(modelBuilder);
        modelBuilder.Entity<UniCore.Infrastructure.Identity.StudentAccountLink>(e =>
        {
            e.ToTable("student_account_links");
            e.HasKey(x => x.UserId);
            e.Property(x => x.UserId).ValueGeneratedNever();
            e.HasIndex(x => x.StudentId).IsUnique();
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<UniCore.Domain.Examinations.PublishedResult>(e => {
            e.ToTable("published_results");
            e.HasKey(x=>x.Id);
            e.HasIndex(x=>x.ExaminationId).IsUnique();
            e.HasOne<UniCore.Domain.Examinations.Examination>().WithMany().HasForeignKey(x=>x.ExaminationId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<UniCore.Domain.Examinations.GradingPolicy>().WithMany().HasForeignKey(x=>x.PolicyId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x=>x.SnapshotJson).HasColumnType("jsonb").IsRequired();
        });

        modelBuilder.ApplyConfiguration(
            new RefreshTokenConfiguration());

        modelBuilder.Entity<ApplicationUser>(entity =>
        {
            entity.ToTable("users");

            entity.Property(user => user.DisplayName)
                .HasMaxLength(200)
                .IsRequired();

            entity.Property(user => user.IsActive)
                .IsRequired();

            entity.Property(user => user.CreatedAtUtc)
                .IsRequired();
        });

        modelBuilder.Entity<IdentityRole<Guid>>()
            .ToTable("roles");

        modelBuilder.Entity<IdentityUserRole<Guid>>()
            .ToTable("user_roles");

        modelBuilder.Entity<IdentityUserClaim<Guid>>()
            .ToTable("user_claims");

        modelBuilder.Entity<IdentityRoleClaim<Guid>>()
            .ToTable("role_claims");

        modelBuilder.Entity<IdentityUserLogin<Guid>>()
            .ToTable("user_logins");

        modelBuilder.Entity<IdentityUserToken<Guid>>()
            .ToTable("user_tokens");
    }
}
