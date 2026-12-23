using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Stp.Api.Services;
using Stp.Core.Domain;
using Stp.Infrastructure.Persistence;

namespace Stp.Api.Controllers;

[ApiController, Route("api/entry/account/{kind}")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class EntryDataController(IDbContextFactory<StpDbContext> factory) : ControllerBase
{
    private async Task<Guid?> Owner(string kind)
    {
        if (kind is not ("draft" or "preferences" or "history")) return null;
        var session = await StpTeamIdentity.FromAsync(HttpContext);
        // Reject stale tabs after an account switch. Only the authenticated cookie selects the owner.
        if (session == null || !Guid.TryParse(Request.Headers["X-Entry-Session"], out var id) || session.Id != id)
            return null;
        return session.Id;
    }

    [HttpGet]
    public async Task<IActionResult> Load(string kind, CancellationToken ct, [FromQuery] int skip = 0)
    {
        var owner = await Owner(kind);
        if (owner == null) return Unauthorized();
        await using var db = await factory.CreateDbContextAsync(ct);
        return Ok(await db.Set<EntryData>().AsNoTracking().Where(x => x.UserId == owner && x.Kind == kind)
            .OrderByDescending(x => x.SavedUtc).ThenBy(x => x.ItemId).Skip(Math.Max(skip,0)).Take(50)
            .Select(x => x.Payload).ToListAsync(ct));
    }

    [HttpPut, RequestSizeLimit(131072)]
    public async Task<IActionResult> Save(string kind, [FromBody] JsonElement body, CancellationToken ct)
    {
        var owner = await Owner(kind);
        if (owner == null) return Unauthorized();
        if (body.ValueKind != JsonValueKind.Object) return BadRequest();
        await using var db = await factory.CreateDbContextAsync(ct);
        var data = db.Set<EntryData>();
        var record = kind == "history" ? null : await data.SingleOrDefaultAsync(x => x.UserId == owner && x.Kind == kind, ct);
        if (record == null)
        {
            record = new EntryData { UserId = owner.Value, Kind = kind, ItemId = kind == "history" ? Guid.NewGuid() : Guid.Empty };
            data.Add(record);
        }
        record.SavedUtc = DateTime.UtcNow;
        record.Payload = body.GetRawText();
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpDelete]
    public async Task<IActionResult> Clear(string kind, CancellationToken ct)
    {
        var owner = await Owner(kind);
        if (owner == null) return Unauthorized();
        await using var db = await factory.CreateDbContextAsync(ct);
        await db.Set<EntryData>().Where(x => x.UserId == owner && x.Kind == kind).ExecuteDeleteAsync(ct);
        return NoContent();
    }
}
