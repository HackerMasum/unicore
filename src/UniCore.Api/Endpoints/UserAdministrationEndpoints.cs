using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using UniCore.Application.Authentication;
using UniCore.Infrastructure.Identity;
using UniCore.Infrastructure.Persistence;

namespace UniCore.Api.Endpoints;

public static class UserAdministrationEndpoints
{
    public sealed record CreateAccountRequest(string DisplayName, string Email,
        string Password, string Role, Guid? StudentId);
    public sealed record AccountRow(Guid Id, string DisplayName, string Email,
        string[] Roles, bool IsActive, bool IsLocked, Guid? StudentId);
    public sealed record StudentOption(Guid Id, string StudentNumber, string Name);

    public static void MapUserAdministrationEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/admin/users")
            .RequireAuthorization(p => p.RequireRole(SystemRoles.SuperAdmin))
            .WithTags("User Administration");
        group.MapGet("/", ListAccounts);
        group.MapGet("/student-options", StudentOptions);
        group.MapPost("/", CreateAccount);
    }

    private static async Task<IResult> ListAccounts(UniCoreDbContext db,
        HttpContext http, CancellationToken ct)
    {
        http.Response.Headers.CacheControl = "no-store";
        var people = await db.Users.AsNoTracking().OrderBy(x => x.DisplayName).ThenBy(x => x.Email)
            .Select(x => new { x.Id, x.DisplayName, x.Email, x.IsActive, x.LockoutEnd }).ToListAsync(ct);
        var roles = await (from ur in db.Set<IdentityUserRole<Guid>>().AsNoTracking()
                           join r in db.Roles.AsNoTracking() on ur.RoleId equals r.Id
                           select new { ur.UserId, r.Name }).ToListAsync(ct);
        var byUser = roles.ToLookup(x => x.UserId, x => x.Name ?? "");
        var links = await db.Set<StudentAccountLink>().AsNoTracking()
            .ToDictionaryAsync(x => x.UserId, x => x.StudentId, ct);
        var now = DateTimeOffset.UtcNow;
        return Results.Ok(people.Select(x => new AccountRow(x.Id, x.DisplayName, x.Email ?? "",
            byUser[x.Id].OrderBy(r => r).ToArray(), x.IsActive,
            x.LockoutEnd.HasValue && x.LockoutEnd.Value > now,
            links.TryGetValue(x.Id, out var studentId) ? studentId : null)).ToArray());
    }

    private static async Task<IResult> StudentOptions(UniCoreDbContext db, HttpContext http,
        CancellationToken ct)
    {
        http.Response.Headers.CacheControl = "no-store";
        var rows = await db.Students.AsNoTracking()
            .Where(s => s.Status == "Active" &&
                !db.Set<StudentAccountLink>().Any(l => l.StudentId == s.Id))
            .OrderBy(s => s.StudentNumber)
            .Select(s => new StudentOption(s.Id, s.StudentNumber, s.FirstName + " " + s.LastName))
            .ToListAsync(ct);
        return Results.Ok(rows);
    }

    private static async Task<IResult> CreateAccount(CreateAccountRequest req,
        UserManager<ApplicationUser> users, RoleManager<IdentityRole<Guid>> roles,
        UniCoreDbContext db, HttpContext http, CancellationToken ct)
    {
        http.Response.Headers.CacheControl = "no-store";
        if (!Guid.TryParse(http.User.FindFirst("sub")?.Value, out var adminId))
            return Results.Unauthorized();
        var admin = await users.FindByIdAsync(adminId.ToString());
        if (admin is not { IsActive: true } || await users.IsLockedOutAsync(admin) ||
            !await users.IsInRoleAsync(admin, SystemRoles.SuperAdmin))
            return Results.Forbid();

        try
        {
            AccountProvisioningRules.Validate(req.DisplayName, req.Email, req.Password,
                req.Role, req.StudentId);
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(new { error = ex.Message });
        }

        var email = req.Email.Trim();
        if (!await roles.RoleExistsAsync(req.Role))
            return Results.Conflict(new { error = "The requested role is not initialized." });
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        try
        {
            if (await users.FindByEmailAsync(email) is not null)
                return Results.Conflict(new { error = "Email already belongs to an account." });
            if (req.StudentId is Guid studentId)
            {
                if (!await db.Students.AnyAsync(s => s.Id == studentId && s.Status == "Active", ct))
                    return Results.BadRequest(new { error = "Select an active student." });
                if (await db.Set<StudentAccountLink>().AnyAsync(l => l.StudentId == studentId, ct))
                    return Results.Conflict(new { error = "Student already has a linked account." });
            }

            var account = new ApplicationUser
            {
                UserName = email, Email = email, DisplayName = req.DisplayName.Trim(),
                IsActive = true, LockoutEnabled = true
            };
            var creation = await users.CreateAsync(account, req.Password);
            if (!creation.Succeeded)
                return IdentityError(creation);
            var assignment = await users.AddToRoleAsync(account, req.Role);
            if (!assignment.Succeeded)
                return IdentityError(assignment);
            if (req.StudentId is Guid linkedStudent)
            {
                db.Set<StudentAccountLink>().Add(new StudentAccountLink
                {
                    UserId = account.Id, StudentId = linkedStudent,
                    LinkedBy = adminId, LinkedUtc = DateTime.UtcNow
                });
                await db.SaveChangesAsync(ct);
            }
            await transaction.CommitAsync(ct);
            return Results.Ok(new AccountRow(account.Id, account.DisplayName, email,
                [req.Role], true, false, req.StudentId));
        }
        catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException
            { SqlState: "23505" or "23503" })
        {
            return Results.Conflict(new { error = "Account or student link conflicts with an existing record." });
        }
    }

    private static IResult IdentityError(IdentityResult result)
    {
        if (result.Errors.Any(e => e.Code is "DuplicateUserName" or "DuplicateEmail"))
            return Results.Conflict(new { error = "Email already belongs to an account." });
        return Results.BadRequest(new { error = string.Join("; ", result.Errors.Select(e => e.Description)) });
    }
}
