using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using UniCore.Application.Attendance;
using UniCore.Application.Teachers;
using UniCore.Domain.Examinations;
using UniCore.Infrastructure.Identity;
using UniCore.Infrastructure.Persistence;

namespace UniCore.Api.Endpoints;

public static class TeacherExamEndpoints
{
    public static void MapTeacherExams(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/teacher/me/exams").RequireAuthorization(p => p.RequireRole("Teacher"));
        group.MapGet("/", (HttpContext http, CancellationToken ct) => Run(http, null, null, ct));
        group.MapGet("/{id:guid}", (HttpContext http, Guid id, CancellationToken ct) => Run(http, id, null, ct));
        group.MapPut("/{id:guid}/marks", (HttpContext http, Guid id, TeacherSubmission submission, CancellationToken ct) =>
            Run(http, id, submission, ct));
    }

    private static async Task<IResult> Run(HttpContext http, Guid? id, TeacherSubmission? input, CancellationToken ct)
    {
        http.Response.Headers.CacheControl = "no-store";
        if (!Guid.TryParse(http.User.FindFirst("sub")?.Value, out var uid)) return Results.Forbid();
        var db = http.RequestServices.GetRequiredService<UniCoreDbContext>();
        var users = http.RequestServices.GetRequiredService<UserManager<ApplicationUser>>();
        var roster = http.RequestServices.GetRequiredService<IAttendanceService>();
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, ct);
            var actor = await users.FindByIdAsync(uid.ToString());
            if (actor is null || !TeacherAccess.Eligible(actor.IsActive, await users.IsLockedOutAsync(actor),
                await users.GetRolesAsync(actor))) return Results.Forbid();
            var teacher = await db.Set<TeacherAccountLink>().Where(l => l.UserId == uid)
                .Select(l => l.TeacherId).SingleOrDefaultAsync(ct);
            if (teacher == Guid.Empty) return Results.Forbid();
            // Options contain only active departments, programs, semesters, courses and teachers.
            var catalog = (await roster.GetOptionsAsync(ct)).Where(c => TeacherMarkRules.Assigned(c, teacher))
                .ToDictionary(c => c.Id);
            var keys = catalog.Keys.ToArray();
            var exams = db.Set<Examination>().Where(e => keys.Contains(e.CourseId));
            if (!id.HasValue)
            {
                var list = await exams.AsNoTracking().OrderByDescending(e => e.ExamDate).ThenBy(e => e.Title).ToListAsync(ct);
                return Results.Ok(list.Select(e => new { e.Id, e.CourseId, CourseCode = catalog[e.CourseId].Code,
                    e.Title, e.Batch, e.ExamDate, e.MaximumMarks, e.IsPublished, e.Revision }).ToArray());
            }
            var exam = await exams.SingleOrDefaultAsync(e => e.Id == id.Value, ct);
            if (exam is null) return Results.Forbid();
            if (input is not null && !TeacherMarkRules.Editable(exam.IsPublished, exam.Revision, input.Revision))
                return Results.Conflict(new { message = "Published or changed examination. Reload the list." });
            var students = (await roster.GetRosterAsync(exam.CourseId, ct)).Students
                .Where(s => TeacherMarkRules.Eligible(s, exam.Batch)).ToArray();
            var allowed = students.Select(s => s.Id).ToHashSet();
            var existing = await db.Set<ExaminationMark>().Where(m => m.ExaminationId == exam.Id)
                .ToDictionaryAsync(m => m.StudentId, ct);
            if (input is null)
                return Results.Ok(new { exam.Revision, exam.IsPublished, exam.MaximumMarks,
                    Students = students.Select(s => new { s.Id, s.StudentNumber, s.FullName,
                        Marks = existing.TryGetValue(s.Id, out var score) ? (decimal?)score.Marks : null }).ToArray() });
            if (!TeacherMarkRules.Valid(input.Marks, exam.MaximumMarks, allowed))
                return Results.BadRequest(new { message = "Invalid marks or student outside this batch." });
            foreach (var item in input.Marks!)
            {
                var value = item.Marks!.Value;
                if (existing.TryGetValue(item.StudentId, out var score)) score.Marks = value;
                else db.Add(new ExaminationMark { ExaminationId = exam.Id, StudentId = item.StudentId, Marks = value });
            }
            exam.Revision++;
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return Results.Ok(new { exam.Revision });
        }
        catch (DbUpdateConcurrencyException) { return Results.Conflict(new { message = "Reload the examination." }); }
        catch (Exception e) when (e.GetBaseException() is Npgsql.PostgresException { SqlState: "40001" or "23505" })
        { return Results.Conflict(new { message = "Concurrent change. Reload the examination." }); }
    }
}
