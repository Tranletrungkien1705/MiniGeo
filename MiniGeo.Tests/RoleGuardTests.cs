using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Routing;
using MiniGeo.Controllers;
using Xunit;

namespace MiniGeo.Tests;

public class RoleGuardTests
{
    private static ClaimsPrincipal User(params string[] roles) => new(new ClaimsIdentity(roles.Select(r => new Claim("role", r)), "test"));

    [Theory]
    [InlineData("service", null, true)]
    [InlineData("VaiLa", null, true)]
    [InlineData("User", "CHUA-GAN", true)]
    [InlineData("User", "VINACORE", false)]
    [InlineData("Warehouse", null, false)]
    public void UnknownRoles_AndUnassignedAccounts_AreExternal(string role, string? tenant, bool external)
    {
        var id = new System.Security.Claims.ClaimsIdentity([new("role", role)], "test");
        if (tenant != null) id.AddClaim(new("tenant", tenant));
        Assert.Equal(external, GeoRoles.IsExternal(new(id)));
    }

    [Theory]
    [InlineData(true, "Dealer")]
    [InlineData(true, "Dealer,Customer")]
    [InlineData(false, "Dealer", "Admin")]
    [InlineData(false, "Kho")]
    [InlineData(false)]
    public void OnlyOutsideRoles_AreExternal(bool expected, params string[] roles) => Assert.Equal(expected, GeoRoles.IsExternal(User(roles)));

    [Fact]
    public void EveryMasterDataWrite_NeedsMasterWrite()
    {
        string[] masters = ["border-gates", "freight-zones", "lead-times", "dealers"];
        var writes = new[] { typeof(ApiV1Controller), typeof(DealerLocatorController) }.SelectMany(t => t.GetMethods())
            .Where(m => m.GetCustomAttributes(typeof(HttpMethodAttribute), false).Cast<HttpMethodAttribute>().Any(a => a.HttpMethods.First() != "GET" && masters.Any(x => a.Template!.StartsWith(x)))).ToList();
        Assert.Equal(13, writes.Count);
        Assert.All(writes, m => Assert.Equal("MasterWrite", ((AuthorizeAttribute)m.GetCustomAttributes(typeof(AuthorizeAttribute), false).Single()).Policy));
    }
}
