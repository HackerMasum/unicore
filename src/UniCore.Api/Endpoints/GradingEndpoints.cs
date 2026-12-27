using Microsoft.EntityFrameworkCore;
using UniCore.Domain.Examinations;
using UniCore.Infrastructure.Persistence;
using System.Security.Claims;
namespace UniCore.Api.Endpoints;
public static class GradingEndpoints
{
    public sealed record RuleInput(decimal LowerLimit,decimal UpperLimit,string LetterGrade,decimal GradePoint,bool IsPassing);
    public sealed record PolicyInput(string Name,decimal MaximumGpa,Guid? PreviousVersionId,RuleInput[] Rules);
    public sealed record PreviewInput(decimal Marks,decimal MaximumMarks);
    public static void MapGradingEndpoints(this IEndpointRouteBuilder app)
    {
        var g=app.MapGroup("/api/grading-policies").RequireAuthorization(p=>p.RequireRole("SuperAdmin","Admin")).WithTags("Grading Policies");
        g.MapGet("/",async (UniCoreDbContext db,CancellationToken ct)=>await db.Set<GradingPolicy>().AsNoTracking().Include(p=>p.Rules).OrderByDescending(p=>p.CreatedUtc).ToListAsync(ct));
        g.MapPost("/",async (PolicyInput r,ClaimsPrincipal user,UniCoreDbContext db,CancellationToken ct)=>{
            if(r.Rules is null || r.Rules.Length>100 || r.Rules.Any(x=>x is null)) return Results.BadRequest("Invalid rules.");
            if(r.PreviousVersionId is Guid previous && !await db.Set<GradingPolicy>().AnyAsync(x=>x.Id==previous,ct)) return Results.BadRequest("Previous policy not found.");
            var policy=new GradingPolicy{Name=r.Name?.Trim()??"",MaximumGpa=r.MaximumGpa,PreviousVersionId=r.PreviousVersionId,CreatedBy=user.FindFirst(ClaimTypes.NameIdentifier)?.Value??user.FindFirst("sub")?.Value??user.Identity?.Name??"unknown"};
            policy.Rules=r.Rules.Select(x=>new GradingRule{GradingPolicyId=policy.Id,LowerLimit=x.LowerLimit,UpperLimit=x.UpperLimit,LetterGrade=x.LetterGrade?.Trim()??"",GradePoint=x.GradePoint,IsPassing=x.IsPassing}).ToList();
            try{policy.Validate();}catch(ArgumentException ex){return Results.BadRequest(ex.Message);}
            db.Add(policy);await db.SaveChangesAsync(ct);return Results.Created($"/api/grading-policies/{policy.Id}",policy);
        });
        g.MapGet("/{id:guid}",async (Guid id,UniCoreDbContext db,CancellationToken ct)=>{
            var p=await db.Set<GradingPolicy>().AsNoTracking().Include(x=>x.Rules).SingleOrDefaultAsync(x=>x.Id==id,ct);
            return p is null?Results.NotFound():Results.Ok(p);
        });
        g.MapPost("/{id:guid}/preview",async (Guid id,PreviewInput r,UniCoreDbContext db,CancellationToken ct)=>{
            var p=await db.Set<GradingPolicy>().AsNoTracking().Include(x=>x.Rules).SingleOrDefaultAsync(x=>x.Id==id,ct);
            if(p is null)return Results.NotFound();
            try{return Results.Ok(p.Calculate(r.Marks,r.MaximumMarks));}catch(ArgumentException ex){return Results.BadRequest(ex.Message);}
        });
    }
}