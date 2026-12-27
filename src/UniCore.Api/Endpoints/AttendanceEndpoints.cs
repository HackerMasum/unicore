using UniCore.Application.Attendance;

namespace UniCore.Api.Endpoints;

public static class AttendanceEndpoints
{
    public static void MapAttendanceEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/attendance")
            .RequireAuthorization(policy => policy.RequireRole("SuperAdmin", "Admin"))
            .WithTags("Attendance Management");
        group.MapGet("/options", async (IAttendanceService service, CancellationToken ct) =>
            await ExecuteAsync(async () => Results.Ok(await service.GetOptionsAsync(ct))));
        group.MapGet("/roster/{courseId:guid}", async (Guid courseId, IAttendanceService service, CancellationToken ct) =>
            await ExecuteAsync(async () => Results.Ok(await service.GetRosterAsync(courseId, ct))));
        group.MapGet("/sessions", async (IAttendanceService service, CancellationToken ct) =>
            await ExecuteAsync(async () => Results.Ok(await service.GetSessionsAsync(ct))));
        group.MapGet("/sessions/{id:guid}", async (Guid id, IAttendanceService service, CancellationToken ct) =>
            await ExecuteAsync(async () => Results.Ok(await service.GetAsync(id, ct))));
        group.MapPost("/sessions", async (AttendanceCreateRequest request, IAttendanceService service, CancellationToken ct) =>
            await ExecuteAsync(async () =>
            {
                var result = await service.CreateAsync(request, ct);
                return Results.Created($"/api/attendance/sessions/{result.Session.Id}", result);
            }));
        group.MapPut("/sessions/{id:guid}", async (Guid id, AttendanceUpdateRequest request, IAttendanceService service, CancellationToken ct) =>
            await ExecuteAsync(async () => Results.Ok(await service.UpdateAsync(id, request, ct))));
        group.MapGet("/reports/{courseId:guid}", async (Guid courseId, IAttendanceService service, CancellationToken ct) =>
            await ExecuteAsync(async () => Results.Ok(await service.GetReportAsync(courseId, ct))));
    }

    private static async Task<IResult> ExecuteAsync(Func<Task<IResult>> action)
    {
        try { return await action(); }
        catch (ArgumentException ex) { return Results.BadRequest(new { message = ex.Message }); }
        catch (KeyNotFoundException ex) { return Results.NotFound(new { message = ex.Message }); }
        catch (AttendanceConflictException ex) { return Results.Conflict(new { message = ex.Message }); }
    }
}
