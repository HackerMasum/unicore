using Microsoft.EntityFrameworkCore;
using UniCore.Application.Attendance;
using UniCore.Domain.Examinations;
using UniCore.Infrastructure.Persistence;
using System.Security.Claims;
using System.Text.Json;
namespace UniCore.Api.Endpoints;
public static class ResultPublicationEndpoints
{
    public sealed record PublishRequest(Guid PolicyId,int Revision);
    public static void MapResultPublicationEndpoints(this IEndpointRouteBuilder app)
    {
        var g=app.MapGroup("/api/examinations").RequireAuthorization(p=>p.RequireRole("SuperAdmin","Admin")).WithTags("Published results");
        g.MapPost("/{id:guid}/publish",async (Guid id,PublishRequest request,UniCoreDbContext db,IAttendanceService roster,ClaimsPrincipal user,CancellationToken ct)=>{
            var exam=await db.Set<Examination>().SingleOrDefaultAsync(x=>x.Id==id,ct);
            if(exam is null)return Results.NotFound();
            if(exam.IsPublished || exam.Revision!=request.Revision)return Results.Conflict("Published or stale examination.");
            var policy=await db.Set<GradingPolicy>().AsNoTracking().Include(x=>x.Rules).SingleOrDefaultAsync(x=>x.Id==request.PolicyId,ct);
            if(policy is null)return Results.NotFound();
            try {
                policy.Validate();
                var rosterData=await roster.GetRosterAsync(exam.CourseId,ct);
                var students=rosterData.Students.Where(s=>!s.LegacyProgramLabel && string.Equals(s.Batch,exam.Batch,StringComparison.OrdinalIgnoreCase)).OrderBy(s=>s.StudentNumber).ToList();
                var marks=await db.Set<ExaminationMark>().AsNoTracking().Where(x=>x.ExaminationId==id).ToDictionaryAsync(x=>x.StudentId,x=>x.Marks,ct);
                if(students.Count==0 || marks.Count!=students.Count || students.Any(s=>!marks.ContainsKey(s.Id)))return Results.BadRequest("Complete marks for the exact verified roster before publishing.");
                var rows=students.Select(s=>{
                    var mark=marks[s.Id];var rule=policy.Calculate(mark,exam.MaximumMarks);
                    return new {StudentId=s.Id,s.StudentNumber,s.FullName,Marks=mark,Percentage=decimal.Round(mark/exam.MaximumMarks*100,2,MidpointRounding.AwayFromZero),rule.LetterGrade,rule.GradePoint,rule.IsPassing};
                }).ToList();
                var actor=user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.FindFirstValue("sub");
                if(string.IsNullOrWhiteSpace(actor))return Results.Forbid();
                var snapshot=new PublishedResult{ExaminationId=id,PolicyId=policy.Id,Revision=exam.Revision,PublishedUtc=DateTime.UtcNow,PublishedBy=actor,SnapshotJson=JsonSerializer.Serialize(new {exam.Title,exam.CourseId,exam.Batch,exam.ExamDate,exam.MaximumMarks,PolicyName=policy.Name,policy.MaximumGpa,Rows=rows})};
                exam.IsPublished=true;exam.Revision++;db.Add(snapshot);
                await db.SaveChangesAsync(ct);
                return Results.Ok(new {snapshot.Id,snapshot.PublishedUtc,exam.Revision});
            }catch(ArgumentException ex){return Results.BadRequest(ex.Message);}catch(DbUpdateConcurrencyException){return Results.Conflict("Examination changed; reload.");}
        });
        g.MapGet("/{id:guid}/published-result",async (Guid id,UniCoreDbContext db,CancellationToken ct)=>{
            var result=await db.Set<PublishedResult>().AsNoTracking().SingleOrDefaultAsync(x=>x.ExaminationId==id,ct);
            return result is null?Results.NotFound():Results.Ok(result);
        });
    }
}