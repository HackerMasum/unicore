using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using UniCore.Domain.Academic;
using UniCore.Domain.Examinations;
using UniCore.Infrastructure.Persistence;

namespace UniCore.Api.Endpoints;

public static class GpaEndpoints
{
    public sealed record Request(string StudentNumber, Guid[] Selected);
    private sealed record Option(Guid Id, Guid ProgramId, Guid CourseId, int Term, string Code,
        decimal Credits, string Title, DateOnly ExamDate, string Letter, decimal Point, bool Passed, decimal Scale);

    public static void MapGpaEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/gpa/preview", Preview)
           .RequireAuthorization(p => p.RequireRole("SuperAdmin","Admin"));
    }

    private static async Task<IResult> Preview(Request request, UniCoreDbContext db, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.StudentNumber) || request.Selected is null)
            return Results.BadRequest("Enter the student number.");
        var number = request.StudentNumber.Trim();
        var student = await db.Students.AsNoTracking().Where(s => s.StudentNumber == number)
            .Select(s => new { s.Id, s.StudentNumber }).SingleOrDefaultAsync(ct);
        if (student is null) return Results.NotFound("Student not found.");
        var catalog = await (from c in db.Set<Course>().AsNoTracking()
                             join t in db.Set<Semester>() on c.ParentId equals t.Id
                             where c.IsActive && t.IsActive && c.Credits > 0
                             select new { c.Id, c.Code, c.Credits, t.SemesterNumber, ProgramId=t.ParentId })
                             .ToDictionaryAsync(c => c.Id, ct);
        var options = new List<Option>();
        var filter = JsonSerializer.Serialize(new { Rows = new[] { new { StudentId = student.Id } } });
        var records = db.Set<PublishedResult>().AsNoTracking()
            .Where(r => EF.Functions.JsonContains(r.SnapshotJson, filter));
        await foreach (var record in records.AsAsyncEnumerable().WithCancellation(ct))
        {
            using var doc = JsonDocument.Parse(record.SnapshotJson);
            var root = doc.RootElement;
            if (!catalog.TryGetValue(root.GetProperty("CourseId").GetGuid(), out var c)) continue;
            var row = root.GetProperty("Rows").EnumerateArray()
                .Single(x => x.GetProperty("StudentId").GetGuid() == student.Id);
            options.Add(new(record.Id,c.ProgramId,c.Id,c.SemesterNumber,c.Code,c.Credits,
                root.GetProperty("Title").GetString() ?? "",root.GetProperty("ExamDate").Deserialize<DateOnly>(),
                row.GetProperty("LetterGrade").GetString() ?? "",row.GetProperty("GradePoint").GetDecimal(),
                row.GetProperty("IsPassing").GetBoolean(),root.GetProperty("MaximumGpa").GetDecimal()));
        }
        var selected = options.Where(o => request.Selected.Contains(o.Id)).ToArray();
        if (selected.Length != request.Selected.Length || selected.Select(o => o.ProgramId).Distinct().Count() > 1)
            return Results.BadRequest("Reload the student and select results from one program.");
        var lines = new List<string>();
        if (selected.Length > 0)
        {
            var rows = selected.Select(o => new GpaCourse(o.CourseId,o.Term,o.Credits,o.Point,o.Passed,o.Scale)).ToArray();
            GpaSummary total;
            try { total = GpaEngine.Calculate(rows); }
            catch (ArgumentException ex) { return Results.BadRequest(ex.Message); }
            var terms = rows.GroupBy(x => x.Term).OrderBy(g => g.Key).ToArray();
            bool complete = terms.Length == terms.Last().Key;
            foreach (var term in terms)
            {
                var missing = catalog.Values.Where(c => c.ProgramId == selected[0].ProgramId &&
                    c.SemesterNumber == term.Key && !term.Any(x => x.CourseId == c.Id)).Select(c => c.Code).ToArray();
                if (missing.Length > 0)
                {
                    complete = false;
                    lines.Add($"Semester {term.Key} | Missing: {string.Join(", ",missing)}");
                    continue;
                }
                var s = GpaEngine.Calculate(term);
                lines.Add($"Semester {term.Key} | GPA {s.Average:F2} / {s.Scale:0.##} | Earned {s.Earned:0.##} of {s.Attempted:0.##} credits");
            }
            lines.Add(complete
                ? $"CGPA through semester {terms.Last().Key}: {total.Average:F2} / {total.Scale:0.##} | Earned {total.Earned:0.##} of {total.Attempted:0.##} credits"
                : "CGPA unavailable. Select all active credit courses from semester 1 through the last selected term.");
        }
        return Results.Ok(new { student.StudentNumber, Options=options.OrderBy(x=>x.Term).ThenBy(x=>x.Code).ThenBy(x=>x.Id), Lines=lines });
    }
}
