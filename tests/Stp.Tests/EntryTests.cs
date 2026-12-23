using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Stp.Api.Controllers;
using Stp.Api.Services;
using Stp.Core.Entry;
using System.Security.Claims;

namespace Stp.Tests;

public class EntryTests
{
    private static readonly EntryTemplate[] Legacy = System.Text.Json.JsonSerializer.Deserialize<EntryTemplate[]>(
        typeof(EntryTests).Assembly.GetManifestResourceStream("Entry.legacy.json")!,TemplateRules.Json)!;
    [Fact]
    public void SharedDefinitionsAreValid()
    {
        Assert.Equal(11, Legacy.Select(t => t.Code).Distinct().Count());
        Assert.All(Legacy, t => Assert.True(TemplateRules.Valid(t), t.Id));
        var birth = Legacy.Single(t => t.Id == "KS");
        Assert.Equal(4, birth.Fields.Single(f => f.Key == "birthDate").Slot);
        Assert.False(TemplateRules.Valid(birth with { Body = "{{fullName}} [Tên ông]" }));
        Assert.False(TemplateRules.Valid(birth with { Body = "{{fullName}} {{unknown}}" }));
        Assert.False(TemplateRules.Valid(birth with { From = 2011, To = 2002 }));
    }

    [Fact]
    public void PrivateCatalogRedactsSourceAndReviewLocations()
    {
        var path=Path.GetTempFileName();
        try
        {
            File.WriteAllText(path,"""
              {"schemaVersion":"1.0.0","yearIndex":{},"byYear":{"2025":{"reviewPapers":["private"],"variants":{"x":{"sources":["private"]}}}},
              "byTab":{},"templates":{},"categories":{},"formats":{},"paperLabels":{},"placeholderByYear":{},"fieldDefinitions":{},
              "masterFallback":{"categories":{},"source":"private"},"source":{"files":"private"},"review":["private"]}
              """);
            var config=new Microsoft.Extensions.Configuration.ConfigurationManager();
            config["SmartEntry:CatalogPath"]=path;
            var catalog=new EntryCatalog(config,null!);
            var snapshot=catalog.Read();
            Assert.NotNull(snapshot);
            Assert.DoesNotContain("private",snapshot.ToJsonString());
            Assert.Same(snapshot,catalog.Read());
        }
        finally {File.Delete(path);}
    }

    [Theory]
    [InlineData(false, 401)]
    [InlineData(true, 403)]
    public async Task CookieGateIgnoresForgedAdminHeader(bool loggedIn, int status)
    {
        using var provider = new ServiceCollection().AddSingleton<IAuthenticationService>(new Session(loggedIn)).BuildServiceProvider();
        var http = new DefaultHttpContext { RequestServices = provider };
        http.Request.Headers["X-Stp-User"] = "admin";
        var controller = new EntryController(null!,null!) { ControllerContext = new() { HttpContext = http } };
        var result = await controller.Save(Legacy[0],default);
        Assert.Equal(status, Assert.IsAssignableFrom<StatusCodeResult>(result).StatusCode);
    }

    [Fact]
    public async Task StaleTabCannotReadAnotherSessionsDraft()
    {
        using var provider = new ServiceCollection().AddSingleton<IAuthenticationService>(new Session(true)).BuildServiceProvider();
        var http = new DefaultHttpContext { RequestServices = provider };
        http.Request.Headers["X-Entry-Session"] = Guid.NewGuid().ToString();
        var controller = new EntryDataController(null!) { ControllerContext = new() { HttpContext = http } };
        Assert.IsType<UnauthorizedResult>(await controller.Load("draft", default));
        Assert.IsType<UnauthorizedResult>(await controller.Clear("history", default));
    }

    private class Session(bool authenticated) : IAuthenticationService
    {
        public Task<AuthenticateResult> AuthenticateAsync(HttpContext context, string? scheme)
        {
            Assert.Equal(StpTeamIdentity.SchemeName,scheme);
            var identity = new ClaimsIdentity(new[] {
                new Claim(ClaimTypes.NameIdentifier,Guid.NewGuid().ToString()), new Claim(ClaimTypes.Name,"Example"),
                new Claim(StpTeamIdentity.ClaimUsername,"test"),new Claim(ClaimTypes.Role,"member")
            },scheme);
            return Task.FromResult(authenticated ? AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity),scheme!)) : AuthenticateResult.NoResult());
        }
        public Task ChallengeAsync(HttpContext c,string? s,AuthenticationProperties? p)=>throw new NotSupportedException();
        public Task ForbidAsync(HttpContext c,string? s,AuthenticationProperties? p)=>throw new NotSupportedException();
        public Task SignInAsync(HttpContext c,string? s,ClaimsPrincipal u,AuthenticationProperties? p)=>throw new NotSupportedException();
        public Task SignOutAsync(HttpContext c,string? s,AuthenticationProperties? p)=>throw new NotSupportedException();
    }
}
