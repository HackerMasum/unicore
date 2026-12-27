using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using UniCore.Application.Attendance;
using UniCore.Application.Teachers;
using UniCore.Domain.Teachers;
using UniCore.Infrastructure.Identity;
using UniCore.Infrastructure.Persistence;
using UniCore.Infrastructure.Persistence.Queries;

namespace UniCore.Api.Endpoints;

public static class TeacherAttendanceEndpoints
{
    public static void MapTeacherAttendance(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/teacher/me/attendance")
            .RequireAuthorization(p => p.RequireRole("Teacher"));
        group.MapGet("/options", (HttpContext h, CancellationToken _) =>
            Run(h, (s, ct) => s.GetOptionsAsync(ct)));
        group.MapGet("/roster/{courseId:guid}", (HttpContext h, Guid courseId) =>
            Run(h, (s, ct) => s.GetRosterAsync(courseId, ct)));
        group.MapGet("/sessions", (HttpContext h, CancellationToken _) =>
            Run(h, (s, ct) => s.GetSessionsAsync(ct)));
        group.MapGet("/sessions/{id:guid}", (HttpContext h, Guid id) =>
            Run(h, (s, ct) => s.GetAsync(id, ct)));
        group.MapPost("/sessions", (HttpContext h, AttendanceCreateRequest request) =>
            Run(h, (s, ct) => s.CreateAsync(request, ct)));
        group.MapPut("/sessions/{id:guid}", (HttpContext h, Guid id, AttendanceUpdateRequest request) =>
            Run(h, (s, ct) => s.UpdateAsync(id, request, ct)));
        group.MapGet("/reports/{courseId:guid}", (HttpContext h, Guid courseId) =>
            Run(h, (s, ct) => s.GetReportAsync(courseId, ct)));
    }

    private static async Task<IResult> Run<T>(HttpContext http,
        Func<IAttendanceService, CancellationToken, Task<T>> action)
    {
        http.Response.Headers.CacheControl = "no-store";
        if (!Guid.TryParse(http.User.FindFirst("sub")?.Value, out var id)) return Results.Forbid();
        var ct = http.RequestAborted;
        var db = http.RequestServices.GetRequiredService<UniCoreDbContext>();
        var users = http.RequestServices.GetRequiredService<UserManager<ApplicationUser>>();
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, ct);
            var user = await users.FindByIdAsync(id.ToString());
            if (user is null || !TeacherAccess.Eligible(user.IsActive, await users.IsLockedOutAsync(user),
                await users.GetRolesAsync(user))) return Results.Forbid();
            var teacher = await (from l in db.Set<TeacherAccountLink>()
                                 join t in db.Set<Teacher>() on l.TeacherId equals t.Id
                                 where l.UserId == id && t.Status == "Active"
                                 select t.Id).SingleOrDefaultAsync(ct);
            if (teacher == Guid.Empty) return Results.Forbid();
            var options = await db.Set<TeacherCourseAssignment>().AsNoTracking()
                .Where(a => a.TeacherId == teacher).Select(a => a.CourseId).ToListAsync(ct);
            var catalog = await new AttendanceService(db).GetOptionsAsync(ct);
            var scope = new TeacherAttendanceScope(teacher, catalog.Where(x => options.Contains(x.Id)).Select(x => x.Id));
            var result = await action(AttendanceService.ForTeacher(db, scope), ct);
            await tx.CommitAsync(ct);
            return Results.Ok(result);
        }
        catch (UnauthorizedAccessException) { return Results.Forbid(); }
        catch (KeyNotFoundException) { return Results.Forbid(); }
        catch (ArgumentException e) { return Results.BadRequest(new { message = e.Message }); }
        catch (AttendanceConflictException e) { return Results.Conflict(new { message = e.Message }); }
        catch (Exception e) when (e.GetBaseException() is Npgsql.PostgresException { SqlState: "40001" })
        { return Results.Conflict(new { message = "Attendance changed. Reload the register." }); }
    }
}
