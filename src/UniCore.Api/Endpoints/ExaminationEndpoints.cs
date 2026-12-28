using Microsoft.EntityFrameworkCore;
using UniCore.Application.Attendance;
using UniCore.Domain.Examinations;
using UniCore.Infrastructure.Persistence;
namespace UniCore.Api.Endpoints;
public static class ExaminationEndpoints
{
    public sealed record AdmitRequest(string? StudentNumber);
    public sealed record CreateRequest(Guid CourseId, string Title, string Batch, DateOnly ExamDate, decimal MaximumMarks);
    public sealed record MarkRequest(Guid StudentId, decimal Marks);
    public sealed record SaveRequest(int Revision, MarkRequest[] Marks);
    public static void MapExaminationEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/examinations").RequireAuthorization(p => p.RequireRole("SuperAdmin", "Admin")).WithTags("Examinations");
        g.MapGet("/", async (UniCoreDbContext db, CancellationToken ct) => await (
            from e in db.Set<Examination>().AsNoTracking()
            join c in db.Set<UniCore.Domain.Academic.Course>() on e.CourseId equals c.Id
            orderby e.ExamDate descending, c.Code, e.Id
            select new { e.Id, e.CourseId, e.Title, e.Batch, e.ExamDate, e.MaximumMarks,
                e.IsPublished, e.Revision, CourseCode = c.Code }).ToListAsync(ct));
        g.MapPost("/{id:guid}/admit-card", async Task<IResult> (Guid id, AdmitRequest request,
            UniCoreDbContext db, IAttendanceService roster, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers["Cache-Control"] = "no-store";
            var number = request.StudentNumber?.Trim();
            if (string.IsNullOrWhiteSpace(number)) return Results.BadRequest("Enter the student number.");
            var exam = await db.Set<Examination>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
            if (exam == null) return Results.NotFound();
            if (exam.IsPublished || string.IsNullOrWhiteSpace(exam.Batch))
                return Results.Conflict("Select an unpublished examination with a batch.");
            var course = (await roster.GetOptionsAsync(ct)).SingleOrDefault(x => x.Id == exam.CourseId);
            if (course == null) return Results.Conflict("Course unavailable.");
            try
            {
                var rows = await roster.GetRosterAsync(exam.CourseId, ct);
                var matches = rows.Students.Where(s => !s.LegacyProgramLabel &&
                    string.Equals(s.Batch, exam.Batch, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(s.StudentNumber, number, StringComparison.Ordinal)).Take(2).ToArray();
                if (matches.Length != 1) return Results.BadRequest("Check student number, course roster and batch.");
                var student = matches[0];
                return Results.Ok(new { exam.Id, exam.Title, exam.Batch, exam.ExamDate,
                    CourseCode = course.Code, CourseName = course.Name, student.StudentNumber, student.FullName });
            }
            catch (ArgumentException) { return Results.Conflict("Reload the course roster."); }
        });
        g.MapPost("/", async (CreateRequest r, UniCoreDbContext db, IAttendanceService roster, CancellationToken ct) => {
            if (string.IsNullOrWhiteSpace(r.Title) || r.Title.Length > 120 || string.IsNullOrWhiteSpace(r.Batch) || r.Batch.Length > 80 || r.MaximumMarks <= 0 || r.MaximumMarks > 10000 || decimal.Round(r.MaximumMarks,2) != r.MaximumMarks || r.ExamDate == default) return Results.BadRequest("Invalid examination details.");
            try {
                var rows = await roster.GetRosterAsync(r.CourseId, ct);
                if (!rows.Students.Any(s => !s.LegacyProgramLabel && string.Equals(s.Batch,r.Batch.Trim(),StringComparison.OrdinalIgnoreCase))) return Results.BadRequest("No verified students in this batch.");
            } catch (ArgumentException ex) { return Results.BadRequest(ex.Message); }
            var exam = new Examination { CourseId=r.CourseId, Title=r.Title.Trim(), Batch=r.Batch.Trim(), ExamDate=r.ExamDate, MaximumMarks=r.MaximumMarks };
            db.Add(exam); await db.SaveChangesAsync(ct); return Results.Created($"/api/examinations/{exam.Id}",exam);
        });
        g.MapGet("/{id:guid}", async (Guid id, UniCoreDbContext db, CancellationToken ct) => {
            var exam=await db.Set<Examination>().FindAsync(new object[]{id},ct);
            if(exam is null) return Results.NotFound();
            var marks=await db.Set<ExaminationMark>().AsNoTracking().Where(x=>x.ExaminationId==id).ToListAsync(ct);
            return Results.Ok(new { exam, marks });
        });
        g.MapPut("/{id:guid}/marks", async (Guid id, SaveRequest r, UniCoreDbContext db, IAttendanceService roster, CancellationToken ct) => {
            var exam=await db.Set<Examination>().FindAsync(new object[]{id},ct);
            if(exam is null) return Results.NotFound();
            if(exam.IsPublished || exam.Revision!=r.Revision) return Results.Conflict("Published or stale examination.");
            if(r.Marks is null || r.Marks.Length==0 || r.Marks.Any(x=>x is null) || r.Marks.Select(x=>x.StudentId).Distinct().Count()!=r.Marks.Length || r.Marks.Any(x=>x.Marks<0 || x.Marks>exam.MaximumMarks || decimal.Round(x.Marks,2)!=x.Marks)) return Results.BadRequest("Invalid marks.");
            UniCore.Application.Attendance.AttendanceRoster rows;
            try { rows=await roster.GetRosterAsync(exam.CourseId,ct); } catch(ArgumentException ex){return Results.BadRequest(ex.Message);}
            var eligible=rows.Students.Where(s=>!s.LegacyProgramLabel && string.Equals(s.Batch,exam.Batch,StringComparison.OrdinalIgnoreCase)).Select(s=>s.Id).ToHashSet();
            if(r.Marks.Any(x=>!eligible.Contains(x.StudentId))) return Results.BadRequest("Student outside verified batch.");
            var existing=await db.Set<ExaminationMark>().Where(x=>x.ExaminationId==id).ToDictionaryAsync(x=>x.StudentId,ct);
            foreach(var m in r.Marks){if(existing.TryGetValue(m.StudentId,out var row)) row.Marks=m.Marks; else db.Add(new ExaminationMark{ExaminationId=id,StudentId=m.StudentId,Marks=m.Marks});}
            exam.Revision++;
            try {await db.SaveChangesAsync(ct);} catch(DbUpdateConcurrencyException){return Results.Conflict("Concurrent change; reload.");}
            return Results.Ok(new {exam.Revision});
        });
    }
}