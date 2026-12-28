using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using UniCore.Infrastructure.Identity;

namespace UniCore.Api.Endpoints;

public sealed record InstitutionProfile(string Name, string ShortName, string Address, string Phone,
    string Email, string Website, string Session, string Logo, Guid Version);

public static class InstitutionEndpoints
{
    public static void MapInstitution(this IEndpointRouteBuilder app, string file)
    {
        var gate = new object();
        InstitutionProfile Read()
        {
            if (!File.Exists(file)) return new("UniCore", "", "", "", "", "", "", "", Guid.Empty);
            return JsonSerializer.Deserialize<InstitutionProfile>(File.ReadAllBytes(file))
                ?? throw new InvalidDataException();
        }

        var group = app.MapGroup("/api/institution").RequireAuthorization();
        group.MapGet("/", (HttpContext context) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            lock (gate) return Results.Ok(Read());
        });
        group.MapPost("/", async Task<IResult> (InstitutionProfile input, HttpContext context, UserManager<ApplicationUser> users) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            if (!Guid.TryParse(context.User.FindFirst("sub")?.Value, out var uid)) return Results.Forbid();
            var actor = await users.FindByIdAsync(uid.ToString());
            if (actor is not { IsActive: true } || await users.IsLockedOutAsync(actor) ||
                !await users.IsInRoleAsync(actor, "SuperAdmin")) return Results.Forbid();
            if (!Valid(input)) return Results.BadRequest("Check institution details and PNG size.");
            lock (gate)
            {
                var folder = Path.GetDirectoryName(file)!;
                Directory.CreateDirectory(folder);
                using var lease = new FileStream(file + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None);
                if (Read().Version != input.Version) return Results.Conflict("Reload settings before saving.");
                var next = input with { Name = input.Name.Trim(), Version = Guid.NewGuid() };
                var temp = file + "." + next.Version.ToString("N");
                try
                {
                    File.WriteAllBytes(temp, JsonSerializer.SerializeToUtf8Bytes(next));
                    File.Move(temp, file, true);
                }
                finally { if (File.Exists(temp)) File.Delete(temp); }
                return Results.Ok(next);
            }
        }).RequireAuthorization(p => p.RequireRole("SuperAdmin"));
    }

    private static bool Valid(InstitutionProfile p)
    {
        static bool Text(string? s, int max) => s != null && s.Length <= max && !s.Any(char.IsControl);
        if (!Text(p.Name,100) || string.IsNullOrWhiteSpace(p.Name) || !Text(p.ShortName,24) ||
            !Text(p.Address,160) || !Text(p.Phone,32) || !Text(p.Email,100) || !Text(p.Website,120) ||
            !Text(p.Session,30) || !Text(p.Logo,174764)) return false;
        if (p.Email.Length > 0 && (!System.Net.Mail.MailAddress.TryCreate(p.Email, out var email) ||
            email.Address != p.Email)) return false;
        if (p.Website.Length > 0 && (!Uri.TryCreate(p.Website, UriKind.Absolute, out var uri) ||
            uri.Scheme is not ("http" or "https") || uri.UserInfo.Length > 0 || uri.Host.Length == 0)) return false;
        if (p.Logo.Length == 0) return true;
        try
        {
            var bytes = Convert.FromBase64String(p.Logo);
            return bytes.Length is >= 45 and <= 131072 &&
                Convert.ToHexString(bytes,0,16) == "89504E470D0A1A0A0000000D49484452" &&
                System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(16)) is > 0 and <= 1024 &&
                System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(20)) is > 0 and <= 1024 &&
                Convert.ToHexString(bytes,bytes.Length-12,12) == "0000000049454E44AE426082";
        }
        catch (FormatException) { return false; }
    }
}
