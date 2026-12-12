using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MiniGeo.Controllers;
using MiniGeo.Data;
using MiniGeo.Services;
using VinaCore.Core;
using Xunit;

namespace MiniGeo.Tests;

public sealed class CopilotAndConsentTests
{
    private sealed class PlatformTestHost : IAsyncDisposable
    {
        private readonly string _dbPath;
        public WebApplication App { get; }
        public HttpClient Client { get; }

        private PlatformTestHost(string dbPath, WebApplication app, HttpClient client)
        {
            _dbPath = dbPath;
            App = app;
            Client = client;
        }

        public static async Task<PlatformTestHost> CreateAsync()
        {
            var dbPath = Path.Combine(Path.GetTempPath(), $"mgeo_copilot_{Guid.NewGuid():N}.db");
            var connStr = $"Data Source={dbPath}";

            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlite(connStr));
            builder.Services.AddScoped<IGeoService, GeoService>();
            builder.Services.AddScoped<ILogisticsService, LogisticsService>();
            builder.Services.AddScoped<IDealerLocatorService, DealerLocatorService>();
            builder.Services.AddScoped<IGeoExportService, GeoExportService>();
            builder.Services.AddSingleton<ICache, RedisCache>();
            builder.Services.AddMiniGeoVinaPlatform(connStr);
            builder.Services.AddControllers().AddApplicationPart(typeof(ApiV1Controller).Assembly);

            var app = builder.Build();
            using (var scope = app.Services.CreateScope())
            {
                await Seeder.SeedAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>());
            }

            app.MapPost("/api/v1/auth/workspace-session", (WorkspaceReq req, HttpContext http, IDataProtectionProvider dp) =>
            {
                var token = GeoLocatorCopilotPlatformExtensions.ProtectSessionCookie(dp, req.UserId, null, req.UserId, req.Role);
                http.Response.Cookies.Append(GeoLocatorCopilotPlatformExtensions.SessionCookieName, token, new CookieOptions { Path = "/" });
                return Results.Ok(new { ok = true });
            });
            app.MapControllers();
            app.UseVinaCorePlatform();
            await app.StartAsync();

            var addr = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
            var handler = new HttpClientHandler { CookieContainer = new CookieContainer(), UseCookies = true };
            var client = new HttpClient(handler) { BaseAddress = new Uri(addr) };
            return new PlatformTestHost(dbPath, app, client);
        }

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await App.StopAsync();
            await App.DisposeAsync();
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(_dbPath)) File.Delete(_dbPath);
        }
    }

    private sealed record WorkspaceReq(string UserId, string Role);

    [Fact]
    public async Task ConsentEndpoints_ReturnPolicy_Enforce400_AndAccept200()
    {
        await using var host = await PlatformTestHost.CreateAsync();

        var policy = await host.Client.GetAsync("/api/v1/consent/policy");
        Assert.Equal(HttpStatusCode.OK, policy.StatusCode);

        var bad = await host.Client.PostAsJsonAsync("/api/v1/consent/accept", new
        {
            userId = "geo-ops-1",
            email = "ops@vinacore.vn",
            fullName = "Phạm Văn Hùng",
            consentProfileAndLogin = false
        });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);

        var ok = await host.Client.PostAsJsonAsync("/api/v1/consent/accept", new
        {
            userId = "geo-ops-1",
            email = "ops@vinacore.vn",
            fullName = "Phạm Văn Hùng",
            role = "Điều phối Logistics",
            consentProfileAndLogin = true,
            consentPreferencesAndAiHistory = true
        });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Contains("MiniGeo", await ok.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task GeoLocatorCopilot_Meta_ReadTools_Rbac_And_InquiryConfirm_WorkAgainstRealDb()
    {
        await using var host = await PlatformTestHost.CreateAsync();

        // 1. Meta + Unauthenticated blocked (401)
        var meta = await host.Client.GetFromJsonAsync<JsonElement>("/api/v1/copilot/meta");
        Assert.Equal("GeoLocatorCopilot", meta.GetProperty("persona").GetProperty("botName").GetString());

        var unauthChat = await host.Client.PostAsJsonAsync("/api/v1/copilot/chat", new { message = "Tìm đại lý gần nhất tại Hà Nội" });
        Assert.Equal(HttpStatusCode.Unauthorized, unauthChat.StatusCode);

        // 2. RBAC: Guest session blocked (401/403)
        await host.Client.PostAsJsonAsync("/api/v1/auth/workspace-session", new WorkspaceReq("guest-01", "Guest"));
        var guestCreate = await host.Client.PostAsJsonAsync("/api/v1/copilot/chat", new { message = "Tạo phiếu tư vấn đại lý cho anh Minh 0903123456" });
        Assert.True(guestCreate.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden);

        // 3. CSKH / Điều phối Logistics: Read tools + stages PendingAction -> Confirm creates DealerInquiryLog in DB!
        await host.Client.PostAsJsonAsync("/api/v1/auth/workspace-session", new WorkspaceReq("cskh-01", "CSKH"));

        var nearest = await host.Client.PostAsJsonAsync("/api/v1/copilot/chat", new { message = "Tìm đại lý gần nhất tại Hà Nội" });
        Assert.Equal(HttpStatusCode.OK, nearest.StatusCode);
        Assert.Equal("find_nearest_dealers", (await nearest.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("toolExecuted").GetString());

        var byProv = await host.Client.PostAsJsonAsync("/api/v1/copilot/chat", new { message = "Danh sách đại lý tại TP. Hồ Chí Minh" });
        Assert.Equal(HttpStatusCode.OK, byProv.StatusCode);
        Assert.Equal("list_dealers_by_province", (await byProv.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("toolExecuted").GetString());

        var coverage = await host.Client.PostAsJsonAsync("/api/v1/copilot/chat", new { message = "Kiểm tra vùng phủ dịch vụ và giá cước Hà Nội" });
        Assert.Equal(HttpStatusCode.OK, coverage.StatusCode);
        Assert.Equal("check_service_coverage_zone", (await coverage.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("toolExecuted").GetString());
        int inqBefore;
        using (var s1 = host.App.Services.CreateScope())
        {
            inqBefore = await s1.ServiceProvider.GetRequiredService<AppDbContext>().DealerInquiryLogs.CountAsync();
        }

        var draft = await host.Client.PostAsJsonAsync("/api/v1/copilot/chat", new { message = "Tạo phiếu tư vấn đại lý cho anh Minh 0903123456 quan tâm Hyundai Tucson" });
        Assert.Equal(HttpStatusCode.OK, draft.StatusCode);
        var actionId = (await draft.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("pendingAction").GetProperty("actionId").GetString()!;

        using (var s2 = host.App.Services.CreateScope())
        {
            Assert.Equal(inqBefore, await s2.ServiceProvider.GetRequiredService<AppDbContext>().DealerInquiryLogs.CountAsync());
        }

        var confirm = await host.Client.PostAsync($"/api/v1/copilot/confirm/{actionId}", null);
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        var entityCode = (await confirm.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("entityCode").GetString()!;

        using (var s3 = host.App.Services.CreateScope())
        {
            var db = s3.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal(inqBefore + 1, await db.DealerInquiryLogs.CountAsync());
            Assert.True(await db.DealerInquiryLogs.AnyAsync(i => i.RequestCode == entityCode));
        }
    }
}
