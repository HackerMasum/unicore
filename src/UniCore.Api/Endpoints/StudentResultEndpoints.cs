using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using UniCore.Domain.Examinations;
using UniCore.Infrastructure.Identity;
using UniCore.Infrastructure.Persistence;

namespace UniCore.Api.Endpoints;

public static class StudentResultEndpoints
{
    public sealed record LinkRequest(Guid UserId, Guid StudentId);

    public static void MapStudentResultEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/admin/student-account-links", Link)
            .RequireAuthorization(p => p.RequireRole("Admin","SuperAdmin"));
        app.MapGet("/api/student/me/results", Mine)
            .RequireAuthorization(p => p.RequireRole("Student"));
        app.MapGet("/student/results", StudentResultPage.Show).AllowAnonymous();
    }

    private static async Task<ApplicationUser?> Current(HttpContext http, UserManager<ApplicationUser> users)
    {
        http.Response.Headers.CacheControl="no-store";
        if (!Guid.TryParse(http.User.FindFirst("sub")?.Value,out var id)) return null;
        var user=await users.FindByIdAsync(id.ToString());
        return user is {IsActive:true} && !await users.IsLockedOutAsync(user) ? user : null;
    }

    private static async Task<IResult> Link(LinkRequest req, HttpContext http, UserManager<ApplicationUser> users,
        UniCoreDbContext db, CancellationToken ct)
    {
        var admin=await Current(http,users);
        if(admin is null || !(await users.IsInRoleAsync(admin,"Admin") || await users.IsInRoleAsync(admin,"SuperAdmin")))
            return Results.Forbid();
        var target=await users.FindByIdAsync(req.UserId.ToString());
        if(target is null || !target.IsActive || !await users.IsInRoleAsync(target,"Student") ||
           !await db.Students.AnyAsync(x=>x.Id==req.StudentId,ct))
            return Results.BadRequest("A student record and active Student account are required.");
        var links=db.Set<StudentAccountLink>();
        if(await links.AnyAsync(x=>x.UserId==req.UserId || x.StudentId==req.StudentId,ct))
            return Results.Conflict("Account or student is already linked.");
        links.Add(new StudentAccountLink {UserId=req.UserId,StudentId=req.StudentId,LinkedBy=admin.Id,LinkedUtc=DateTime.UtcNow});
        try { await db.SaveChangesAsync(ct); }
        catch(DbUpdateException e) when(e.InnerException is Npgsql.PostgresException {SqlState:"23505"})
        { return Results.Conflict("Account or student is already linked."); }
        return Results.Ok(req);
    }

    private static async Task<IResult> Mine(HttpContext http, UserManager<ApplicationUser> users,
        UniCoreDbContext db, CancellationToken ct)
    {
        var user=await Current(http,users);
        if(user is null || !await users.IsInRoleAsync(user,"Student")) return Results.Forbid();
        var student=await (from link in db.Set<StudentAccountLink>()
                           join s in db.Students on link.StudentId equals s.Id
                           where link.UserId==user.Id
                           select new {s.Id,s.StudentNumber,s.FirstName,s.LastName}).SingleOrDefaultAsync(ct);
        if(student is null) return Results.Forbid();
        var filter=JsonSerializer.Serialize(new {Rows=new[]{new {StudentId=student.Id}}});
        var records=from r in db.Set<PublishedResult>().AsNoTracking()
                    join e in db.Set<Examination>() on r.ExaminationId equals e.Id
                    join c in db.Set<UniCore.Domain.Academic.Course>() on e.CourseId equals c.Id
                    where e.IsPublished && EF.Functions.JsonContains(r.SnapshotJson,filter)
                    orderby r.PublishedUtc descending
                    select new {r.SnapshotJson,r.PublishedUtc,c.Code};
        var results=new List<object>();
        await foreach(var r in records.AsAsyncEnumerable().WithCancellation(ct))
        {
            using var doc=JsonDocument.Parse(r.SnapshotJson);
            var root=doc.RootElement;
            var row=root.GetProperty("Rows").EnumerateArray().Single(x=>x.GetProperty("StudentId").GetGuid()==student.Id);
            results.Add(new {r.Code,r.PublishedUtc,Title=root.GetProperty("Title").GetString(),
                ExamDate=root.GetProperty("ExamDate").GetString(),MaximumMarks=root.GetProperty("MaximumMarks").GetDecimal(),
                Marks=row.GetProperty("Marks").GetDecimal(),Percentage=row.GetProperty("Percentage").GetDecimal(),
                LetterGrade=row.GetProperty("LetterGrade").GetString(),GradePoint=row.GetProperty("GradePoint").GetDecimal(),
                IsPassing=row.GetProperty("IsPassing").GetBoolean()});
        }
        return Results.Ok(new {student.StudentNumber,Name=student.FirstName+" "+student.LastName,Results=results});
    }
}
