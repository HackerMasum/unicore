using Microsoft.EntityFrameworkCore;
using UniCore.Application.Attendance;
using UniCore.Domain.Examinations;
using UniCore.Infrastructure.Persistence;
namespace UniCore.Api.Endpoints;
public static class ResultPreviewEndpoints
{
    public static void MapResultPreviewEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/examinations/{id:guid}/result-preview/{policyId:guid}", async (Guid id, Guid policyId, UniCoreDbContext db, IAttendanceService roster, CancellationToken ct) => {
            var exam=await db.Set<Examination>().AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id,ct);
            var policy=await db.Set<GradingPolicy>().AsNoTracking().Include(x=>x.Rules).SingleOrDefaultAsync(x=>x.Id==policyId,ct);
            if(exam is null || policy is null)return Results.NotFound();
            try {
                policy.Validate();
                var students=await roster.GetRosterAsync(exam.CourseId,ct);
                var marks=await db.Set<ExaminationMark>().AsNoTracking().Where(x=>x.ExaminationId==id).ToDictionaryAsync(x=>x.StudentId,x=>x.Marks,ct);
                var rows=new List<PreviewRow>();
                foreach(var s in students.Students.Where(s=>!s.LegacyProgramLabel && string.Equals(s.Batch,exam.Batch,StringComparison.OrdinalIgnoreCase)).OrderBy(s=>s.StudentNumber)){
                    if(!marks.TryGetValue(s.Id,out var m)){rows.Add(new(s.StudentNumber,s.FullName,null,null,null,null,null));continue;}
                    var rule=policy.Calculate(m,exam.MaximumMarks);
                    rows.Add(new(s.StudentNumber,s.FullName,m,decimal.Round(m/exam.MaximumMarks*100,2,MidpointRounding.AwayFromZero),rule.LetterGrade,rule.GradePoint,rule.IsPassing));
                }
                return Results.Ok(new {exam.Title, exam.MaximumMarks, PolicyName=policy.Name, PolicyId=policy.Id, exam.Revision, Rows=rows, ExcludedSavedMarks=marks.Count-rows.Count(r=>r.Marks.HasValue)});
            }catch(ArgumentException ex){return Results.BadRequest(ex.Message);}
        }).RequireAuthorization(p=>p.RequireRole("SuperAdmin","Admin")).WithTags("Results");
    }
    public sealed record PreviewRow(string StudentNumber,string FullName,decimal? Marks,decimal? Percentage,string? LetterGrade,decimal? GradePoint,bool? IsPassing);
}