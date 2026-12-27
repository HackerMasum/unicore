using Microsoft.EntityFrameworkCore;
using UniCore.Domain.Examinations;
namespace UniCore.Infrastructure.Persistence.Configurations;
public static class GradingConfiguration
{
    public static void Configure(ModelBuilder model)
    {
        model.Entity<GradingPolicy>(e=>{
            e.ToTable("grading_policies"); e.HasKey(x=>x.Id);
            e.Property(x=>x.Name).HasMaxLength(120).IsRequired();
            e.Property(x=>x.CreatedBy).HasMaxLength(256).IsRequired();
            e.Property(x=>x.MaximumGpa).HasPrecision(5,2);
            e.HasOne<GradingPolicy>().WithMany().HasForeignKey(x=>x.PreviousVersionId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x=>x.Rules).WithOne().HasForeignKey(x=>x.GradingPolicyId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<GradingRule>(e=>{
            e.ToTable("grading_rules");e.HasKey(x=>x.Id);
            e.Property(x=>x.LetterGrade).HasMaxLength(16).IsRequired();
            e.Property(x=>x.LowerLimit).HasPrecision(5,2);
            e.Property(x=>x.UpperLimit).HasPrecision(5,2);
            e.Property(x=>x.GradePoint).HasPrecision(5,2);
        });
    }
}