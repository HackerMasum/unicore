using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using UniCore.Domain.Fees;
using UniCore.Infrastructure.Identity;
using UniCore.Infrastructure.Persistence;

namespace UniCore.Api.Endpoints;

public static class FeeEndpoints
{
    public sealed record IssueRequest(Guid StudentId, string? Reference, string? Description, decimal Amount);
    public sealed record PaymentRequest(decimal Amount, decimal? ExpectedPaid, string? Receipt);

    public static void MapFees(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/accounts")
            .RequireAuthorization(p => p.RequireRole("Admin", "SuperAdmin"));
        group.AddEndpointFilter(async (context, next) =>
        {
            var http = context.HttpContext;
            http.Response.Headers.CacheControl = "no-store";
            if (!Guid.TryParse(http.User.FindFirst("sub")?.Value, out var id)) return Results.Forbid();
            var users = http.RequestServices.GetRequiredService<UserManager<ApplicationUser>>();
            var user = await users.FindByIdAsync(id.ToString());
            if (user is not { IsActive: true } || await users.IsLockedOutAsync(user) ||
                !(await users.IsInRoleAsync(user, "Admin") || await users.IsInRoleAsync(user, "SuperAdmin")))
                return Results.Forbid();
            http.Items[typeof(FeeEndpoints)] = id;
            try { return await next(context); }
            catch (DbUpdateConcurrencyException) { return Results.Conflict("Balance changed. Refresh first."); }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23505" })
            { return Results.Conflict("Invoice reference or receipt already recorded. Reload the statement."); }
        });
        group.MapGet("/statement", Statement);
        group.MapPost("/invoices", Issue);
        group.MapPost("/invoices/{id:guid}/payments", Pay);
    }

    private static async Task<IResult> Statement(string studentNumber, UniCoreDbContext db, CancellationToken ct)
    {
        var number = studentNumber.Trim();
        if (number.Length is 0 or > 100) return Results.BadRequest();
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, ct);
        var student = await db.Students.Where(x => x.StudentNumber == number)
            .Select(x => new { x.Id, x.StudentNumber, Name = x.FirstName + " " + x.LastName, x.Status })
            .SingleOrDefaultAsync(ct);
        if (student == null) return Results.NotFound();
        var invoices = await db.Set<FeeInvoice>().AsNoTracking().Where(x => x.StudentId == student.Id)
            .OrderByDescending(x => x.CreatedUtc).ToListAsync(ct);
        var payments = await (from p in db.Set<FeePayment>().AsNoTracking()
                              join i in db.Set<FeeInvoice>() on p.InvoiceId equals i.Id
                              where i.StudentId == student.Id orderby p.RecordedUtc descending select p).ToListAsync(ct);
        await tx.CommitAsync(ct);
        var billed = invoices.Sum(x => x.Amount);
        var paid = invoices.Sum(x => x.Paid);
        return Results.Ok(new { student, currency = "BDT", billed, paid, outstanding = billed - paid, invoices, payments });
    }

    private static async Task<IResult> Issue(IssueRequest body, HttpContext http, UniCoreDbContext db, CancellationToken ct)
    {
        if (!await db.Students.AnyAsync(x => x.Id == body.StudentId && x.Status == "Active", ct))
            return Results.BadRequest("Select an active student.");
        FeeInvoice bill;
        try { bill = FeeInvoice.Issue(body.StudentId, body.Reference, body.Description, body.Amount,
            (Guid)http.Items[typeof(FeeEndpoints)]!); }
        catch (ArgumentException ex) { return Results.BadRequest(ex.Message); }
        db.Add(bill);
        await db.SaveChangesAsync(ct);
        return Results.Ok(bill);
    }

    private static async Task<IResult> Pay(Guid id, PaymentRequest body, HttpContext http, UniCoreDbContext db, CancellationToken ct)
    {
        if (body.ExpectedPaid is not decimal expected) return Results.BadRequest("Expected paid amount required.");
        var bill = await db.Set<FeeInvoice>().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (bill == null) return Results.NotFound();
        FeePayment entry;
        try { entry = bill.Record(body.Amount, expected, body.Receipt, (Guid)http.Items[typeof(FeeEndpoints)]!); }
        catch (ArgumentException ex) { return Results.BadRequest(ex.Message); }
        catch (InvalidOperationException ex) { return Results.Conflict(ex.Message); }
        db.Add(entry);
        await db.SaveChangesAsync(ct);
        return Results.Ok(entry);
    }
}
