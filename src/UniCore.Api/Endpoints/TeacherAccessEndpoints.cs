using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using UniCore.Application.Teachers;
using UniCore.Domain.Academic;
using UniCore.Domain.Teachers;
using UniCore.Infrastructure.Identity;
using UniCore.Infrastructure.Persistence;

namespace UniCore.Api.Endpoints;

public static class TeacherAccessEndpoints
{
    public sealed record LinkRequest(Guid UserId, Guid TeacherId);

    public static void MapTeacherAccessEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/admin/teacher-links/profiles", Profiles)
            .RequireAuthorization(p => p.RequireRole("SuperAdmin"));
        app.MapPost("/api/admin/teacher-links", Link)
            .RequireAuthorization(p => p.RequireRole("SuperAdmin"));
        app.MapGet("/api/teacher/me/courses", Mine)
            .RequireAuthorization(p => p.RequireRole("Teacher"));
    }

    private static async Task<ApplicationUser?> Current(HttpContext http,
        UserManager<ApplicationUser> users)
    {
        http.Response.Headers.CacheControl = "no-store";
        if (!Guid.TryParse(http.User.FindFirst("sub")?.Value, out var id)) return null;
        var actor = await users.FindByIdAsync(id.ToString());
        return actor is { IsActive: true } && !await users.IsLockedOutAsync(actor) ? actor : null;
    }

    private static async Task<IResult> Profiles(HttpContext http, UserManager<ApplicationUser> users,
        UniCoreDbContext db, CancellationToken ct)
    {
        var admin = await Current(http, users);
        if (admin is null || !await users.IsInRoleAsync(admin, "SuperAdmin")) return Results.Forbid();
        var profiles = await (from t in db.Set<Teacher>().AsNoTracking()
                              join link in db.Set<TeacherAccountLink>() on t.Id equals link.TeacherId into links
                              from row in links.DefaultIfEmpty()
                              where t.Status == "Active" || row != null
                              orderby t.EmployeeNumber
                              select new { TeacherId = t.Id, t.EmployeeNumber, t.FullName, t.Status,
                                  UserId = row == null ? (Guid?)null : row.UserId }).ToListAsync(ct);
        return Results.Ok(profiles);
    }

    private static async Task<IResult> Link(LinkRequest request, HttpContext http,
        UserManager<ApplicationUser> users, UniCoreDbContext db, CancellationToken ct)
    {
        var admin = await Current(http, users);
        if (admin is null || !await users.IsInRoleAsync(admin, "SuperAdmin")) return Results.Forbid();
        if (request.UserId == Guid.Empty || request.TeacherId == Guid.Empty ||
            request.UserId == admin.Id) return Results.BadRequest();
        var account = await users.FindByIdAsync(request.UserId.ToString());
        if (account is null || !TeacherAccess.Eligible(account.IsActive,
            await users.IsLockedOutAsync(account), await users.GetRolesAsync(account)))
            return Results.BadRequest(new { error = "Select an active, unlocked Teacher account." });
        if (!await db.Set<Teacher>().AnyAsync(t => t.Id == request.TeacherId && t.Status == "Active", ct))
            return Results.BadRequest(new { error = "Select an active Teacher profile." });

        db.Set<TeacherAccountLink>().Add(new TeacherAccountLink
        {
            UserId = account.Id, TeacherId = request.TeacherId,
            LinkedBy = admin.Id, LinkedUtc = DateTime.UtcNow
        });
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException
            { SqlState: "23505" or "23503" })
        {
            return Results.Conflict(new { error = "Account or profile already linked or unavailable." });
        }
        return Results.Ok(request);
    }

    private static async Task<IResult> Mine(HttpContext http, UserManager<ApplicationUser> users,
        UniCoreDbContext db, CancellationToken ct)
    {
        var actor = await Current(http, users);
        if (actor is null || !TeacherAccess.Eligible(actor.IsActive,
            await users.IsLockedOutAsync(actor), await users.GetRolesAsync(actor))) return Results.Forbid();

        var scope = from link in db.Set<TeacherAccountLink>().AsNoTracking()
                    join teacher in db.Set<Teacher>() on link.TeacherId equals teacher.Id
                    where link.UserId == actor.Id && teacher.Status == "Active"
                    select teacher.Id;
        var id = await scope.Select(x => (Guid?)x).SingleOrDefaultAsync(ct);
        if (id is null || id == Guid.Empty) return Results.Forbid();
        var rows = await (from teacherId in scope
                          join a in db.Set<TeacherCourseAssignment>() on teacherId equals a.TeacherId
                          join c in db.Set<Course>() on a.CourseId equals c.Id
                          where c.IsActive
                          orderby c.Code
                          select new { a.TeacherId, a.CourseId, c.Code, c.Name, c.Credits, c.IsActive })
                          .ToListAsync(ct);
        if (rows.Any(r => !TeacherAccess.Matches(id, r.TeacherId, r.IsActive))) return Results.Forbid();
        return Results.Ok(rows.Select(r => new { r.CourseId, r.Code, r.Name, r.Credits }));
    }
}
