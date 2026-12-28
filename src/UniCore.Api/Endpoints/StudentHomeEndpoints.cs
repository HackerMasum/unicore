using System.Text.Json;
using UniCore.Domain.Examinations;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using UniCore.Application.Students;
using UniCore.Domain.Academic;
using UniCore.Domain.Attendance;
using UniCore.Infrastructure.Identity;
using UniCore.Infrastructure.Persistence;
using AcademicProgram = UniCore.Domain.Academic.Program;

namespace UniCore.Api.Endpoints;

public static class StudentHomeEndpoints
{
    public static void MapStudentHome(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/student/me/transcript", ReadTranscript)
            .RequireAuthorization(p => p.RequireRole("Student"));
        app.MapGet("/api/student/me/dashboard", ReadHome)
            .RequireAuthorization(p => p.RequireRole("Student"));
    }

    private sealed record TranscriptRow(int Semester, string Code, string Name, decimal Credits,
        int Count, string? Letter, decimal? Point, bool? Passed);

    private static Task<IResult> ReadTranscript(HttpContext http, UserManager<ApplicationUser> users,
        UniCoreDbContext db, CancellationToken ct) => ReadCore(http, users, db, ct, true);

    private static Task<IResult> ReadHome(HttpContext http, UserManager<ApplicationUser> users,
        UniCoreDbContext db, CancellationToken ct) => ReadCore(http, users, db, ct, false);

    private static async Task<IResult> ReadCore(HttpContext http, UserManager<ApplicationUser> users,
        UniCoreDbContext db, CancellationToken ct, bool transcript)
    {
        http.Response.Headers.CacheControl = "no-store";
        if (!Guid.TryParse(http.User.FindFirst("sub")?.Value, out var uid)) return Results.Forbid();
        if (http.Request.Query.Count != 0) return Results.BadRequest();
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, ct);
        var user = await users.FindByIdAsync(uid.ToString());
        if (user is not { IsActive: true } || await users.IsLockedOutAsync(user) ||
            !await users.IsInRoleAsync(user, "Student")) return Results.Forbid();

        var student = await (from link in db.Set<StudentAccountLink>().AsNoTracking()
                             join s in db.Students on link.StudentId equals s.Id
                             where link.UserId == uid && s.Status == "Active"
                             select new { s.Id, s.StudentNumber, Name = s.FirstName + " " + s.LastName,
                                 s.Faculty, s.Department, s.Program, s.Semester, s.Batch, s.Section, s.AcademicSession })
                             .SingleOrDefaultAsync(ct);
        if (student is null) return Results.Forbid();
        var terms = await (from sem in db.Set<Semester>().AsNoTracking()
                           join prog in db.Set<AcademicProgram>() on sem.ParentId equals prog.Id
                           join dep in db.Set<Department>() on prog.ParentId equals dep.Id
                           join fac in db.Set<Faculty>() on dep.ParentId equals fac.Id
                           where fac.IsActive && dep.IsActive && prog.IsActive && sem.IsActive
                           select new StudentTerm(sem.Id, fac.Code, fac.Name, dep.Code, dep.Name,
                               prog.Code, prog.Name, sem.SemesterNumber)).ToListAsync(ct);
        var term = StudentHomeRules.Resolve(terms, student.Faculty, student.Department, student.Program, student.Semester);
        if (transcript)
        {
            var sheet = new List<TranscriptRow>();
            var summary = await GetPreview(db, student.Id, term, ct, sheet);
            if (summary == null || sheet.Count == 0)
                return Results.Conflict("Check the academic record and active course catalog.");
            return Results.Ok(new { student.StudentNumber, student.Name, student.Program, student.Department,
                student.Batch, student.AcademicSession, Progress = summary, Courses = sheet });
        }
        var courses = await db.Set<Course>().AsNoTracking()
            .Where(c => c.IsActive && term != null && c.ParentId == term)
            .OrderBy(c => c.Code).Select(c => new { c.Code, c.Name, c.Credits }).ToListAsync(ct);
        var marks = await (from mark in db.Set<AttendanceMark>().AsNoTracking()
                           join session in db.Set<AttendanceSession>() on mark.SessionId equals session.Id
                           join course in db.Set<Course>() on session.CourseId equals course.Id
                           where mark.StudentId == student.Id
                           select new { session.CourseId, course.Code, course.Name, mark.Status }).ToListAsync(ct);
        var attendance = marks.GroupBy(m => new { m.CourseId, m.Code, m.Name }).OrderBy(g => g.Key.Code)
            .Select(g => new { g.Key.Code, g.Key.Name, Counts = StudentHomeRules.Summarize(g.Select(m => m.Status)) }).ToArray();
        var preview = await GetPreview(db, student.Id, term, ct);
        return Results.Ok(new { Progress = preview, student.StudentNumber, student.Name, student.Faculty, student.Department,
            student.Program, student.Semester, student.Batch, student.Section, student.AcademicSession,
            TermMatched = term.HasValue, Courses = courses, Attendance = attendance,
            Overall = StudentHomeRules.Summarize(marks.Select(m => m.Status)) });
    }

    private static async Task<StudentGpaPreview?> GetPreview(UniCoreDbContext db, Guid studentId, Guid? termId, CancellationToken ct, List<TranscriptRow>? sheet = null)
    {
        if (termId is not Guid currentId) return null;
        var current = await db.Set<Semester>().AsNoTracking().SingleAsync(s => s.Id == currentId, ct);
        var catalog = await (from course in db.Set<Course>().AsNoTracking()
                              join sem in db.Set<Semester>() on course.ParentId equals sem.Id
                              where sem.ParentId == current.ParentId && sem.IsActive && course.IsActive &&
                                  course.Credits > 0 && sem.SemesterNumber <= current.SemesterNumber
                              orderby sem.SemesterNumber, course.Code
                              select new { course.Id, course.Code, course.Name, sem.SemesterNumber, course.Credits }).ToArrayAsync(ct);
        var required = catalog.Select(c => new CreditRequirement(c.Id, c.SemesterNumber, c.Credits)).ToArray();
        var ids = required.Select(c => c.CourseId).ToArray();
        var filter = JsonSerializer.Serialize(new { Rows = new[] { new { StudentId = studentId } } });
        var records = from result in db.Set<PublishedResult>().AsNoTracking()
                      join exam in db.Set<Examination>() on result.ExaminationId equals exam.Id
                      where exam.IsPublished && ids.Contains(exam.CourseId) &&
                          EF.Functions.JsonContains(result.SnapshotJson, filter)
                      select new { exam.CourseId, result.SnapshotJson };
        var letters = new Dictionary<Guid, string?>();
        var points = new List<PublishedPoint>();
        await foreach (var item in records.AsAsyncEnumerable().WithCancellation(ct))
        {
            using var doc = JsonDocument.Parse(item.SnapshotJson);
            var root = doc.RootElement;
            if (root.GetProperty("CourseId").GetGuid() != item.CourseId) return null;
            var own = root.GetProperty("Rows").EnumerateArray()
                .Where(r => r.GetProperty("StudentId").GetGuid() == studentId).Take(2).ToArray();
            if (own.Length != 1) return null;
            if (sheet != null)
                letters[item.CourseId] = own[0].TryGetProperty("LetterGrade", out var grade) ? grade.GetString() : null;
            points.Add(new(item.CourseId, own[0].GetProperty("GradePoint").GetDecimal(),
                own[0].GetProperty("IsPassing").GetBoolean(), root.GetProperty("MaximumGpa").GetDecimal()));
        }
        if (sheet != null)
        {
            var byCourse = points.ToLookup(p => p.CourseId);
            foreach (var course in catalog)
            {
                var matches = byCourse[course.Id].ToArray();
                var score = matches.Length == 1 ? matches[0] : null;
                sheet.Add(new(course.SemesterNumber, course.Code, course.Name, course.Credits, matches.Length,
                    score == null ? null : letters[course.Id], score?.Point, score?.Passed));
            }
        }
        return StudentGpaPreview.Build(current.SemesterNumber, required, points);
    }
}
