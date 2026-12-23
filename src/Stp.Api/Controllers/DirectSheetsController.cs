using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Stp.Api.Services;
using Stp.Infrastructure.Persistence;
using System.Text.RegularExpressions;

namespace Stp.Api.Controllers;

public record EntryWrite(string Year,string Gid,string Code,string TemplateId,string FormatId,int Start,string[] Lines);
public record EntryReceipt(bool Ok,string[]? Lines);

[ApiController, Route("api/entry")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DirectSheetsController(EntryCatalog catalog,IConfiguration configuration,
    IHttpClientFactory factory,IDbContextFactory<StpDbContext> databases,TeamAudit audit) : ControllerBase
{
    [HttpGet("catalog")]
    public async Task<IActionResult> Catalog()
    {
        if(await StpTeamIdentity.FromAsync(HttpContext) is null) return Unauthorized();
        return catalog.Read() is {} data ? Ok(data) : NotFound();
    }

    [HttpPost("sheets"),RequestSizeLimit(1_000_000)]
    public async Task<IActionResult> Save(EntryWrite input,CancellationToken ct)
    {
        var user = await StpTeamIdentity.FromAsync(HttpContext);
        if (user == null) return Unauthorized();
        if (!Request.Headers.ContainsKey("X-Entry-Session") ||
            !Guid.TryParse(Request.Headers["X-Entry-Session"], out var id) || id != user.Id)
            return StatusCode(403);
        var data = catalog.Read();
        if(data == null || input.Start < 2 || input.Lines.Length is 0 or > 1000 ||
           input.Lines.Any(x => string.IsNullOrWhiteSpace(x) || x.Length > 20000 ||
                Regex.IsMatch(x,@"^\s*[=+\-@]|\{\{|\}\}|\[[^\]]*\]|kèm theo dự kiến|ghi chú nội bộ|tham khảo mẫu",RegexOptions.IgnoreCase)) ||
           data["byYear"]?[input.Year]?[input.Code]?["variants"]?[input.TemplateId]?["formats"]?[input.FormatId] == null ||
           data["byTab"]?[input.Year]?[input.Gid]?[input.TemplateId+"|"+input.FormatId] == null ||
           data["formats"]?[input.FormatId]?["provisional"]?.GetValue<bool>() == true)
            return BadRequest();
        var key = configuration["SmartEntry:Secret"];
        if(string.IsNullOrEmpty(key) || key.Length<32 ||
           !Uri.TryCreate(configuration["SmartEntry:WebApp"], UriKind.Absolute,out var url) ||
           url.Scheme != "https" || url.Host != "script.google.com" || !url.AbsolutePath.EndsWith("/exec"))
            return StatusCode(503);
        await using var db = await databases.CreateDbContextAsync(ct);
        if(!await db.StpUsers.AnyAsync(x=>x.Id==user.Id && x.IsActive,ct)) return StatusCode(403);
        try
        {
            using var response=await factory.CreateClient().PostAsJsonAsync(url,new { key, input },ct);
            if (!response.IsSuccessStatusCode) return StatusCode(502);
            var result=await response.Content.ReadFromJsonAsync<EntryReceipt>(ct);
            if (result?.Ok!=true || result.Lines==null || !input.Lines.SequenceEqual(result.Lines)) return Conflict();
            audit.Write(user.DisplayName,"entry.sheets","template",input.TemplateId,$"{input.Lines.Length} rows");
            return Ok(result);
        }
        catch(Exception e) when (e is HttpRequestException or System.Text.Json.JsonException or TaskCanceledException)
        {
            return StatusCode(502);
        }
    }
}
