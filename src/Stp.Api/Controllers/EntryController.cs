using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Stp.Api.Services;
using Stp.Core.Domain;
using Stp.Core.Entry;
using Stp.Infrastructure.Persistence;

namespace Stp.Api.Controllers;

[ApiController, Route("api/entry/templates")]
public sealed class EntryController(IDbContextFactory<StpDbContext> factory, TeamAudit audit) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct, [FromQuery] string? id = null, [FromQuery] int skip = 0)
    {
        if (await StpTeamIdentity.FromAsync(HttpContext) is null) return Unauthorized();
        await using var db = await factory.CreateDbContextAsync(ct);
        var all = db.Set<EntryVersion>().AsNoTracking();
        var query = id == null
            ? all.Where(v => !all.Any(n => n.TemplateId == v.TemplateId && n.Version > v.Version))
            : all.Where(v => v.TemplateId == id);
        var rows = await query.OrderBy(x => x.TemplateId).ThenByDescending(x => x.Version)
            .Skip(Math.Max(skip, 0)).Take(100).Select(x => x.Definition).ToListAsync(ct);
        return Ok(rows.Select(x => JsonSerializer.Deserialize<EntryTemplate>(x, TemplateRules.Json)));
    }

    [HttpPost, RequestSizeLimit(65536)]
    public async Task<IActionResult> Save(EntryTemplate input, CancellationToken ct)
    {
        var user = await StpTeamIdentity.FromAsync(HttpContext);
        if (user == null) return Unauthorized();
        if (user.Role != "admin") return StatusCode(403);
        if (!TemplateRules.Valid(input)) return BadRequest();
        await using var db = await factory.CreateDbContextAsync(ct);
        if (!await db.StpUsers.AnyAsync(u => u.Id == user.Id && u.IsActive && u.Role == "admin", ct))
            return StatusCode(403);
        var original = TemplateRules.Defaults.FirstOrDefault(t => t.Id == input.Id);
        var current = await db.Set<EntryVersion>().Where(v => v.TemplateId == input.Id)
            .OrderByDescending(v => v.Version).FirstOrDefaultAsync(ct);
        var prior = current == null ? original : JsonSerializer.Deserialize<EntryTemplate>(current.Definition, TemplateRules.Json);
        if (input.Version != (prior?.Version ?? 0) || prior != null && prior.Code != input.Code)
            return Conflict();
        var next = input with { Version = input.Version + 1 };
        db.Add(new EntryVersion { TemplateId = input.Id, Version = next.Version, EditorId = user.Id,
            Definition = JsonSerializer.Serialize(next, TemplateRules.Json) });
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) when (!ct.IsCancellationRequested)
        {
            if (await db.Set<EntryVersion>().AnyAsync(v => v.TemplateId == next.Id && v.Version == next.Version, ct))
                return Conflict();
            throw;
        }
        audit.Write(user.DisplayName, "entry.version", "template", input.Id, $"v{next.Version}");
        return Ok(next);
    }
}
