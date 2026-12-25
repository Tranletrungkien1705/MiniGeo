using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using MiniGeo.Data;
using MiniGeo.Endpoints;
using MiniGeo.Services;
using Serilog;
using VinaCore.Core;
using VinaCore.Core.Auth;

JwtSecurityTokenHandler.DefaultMapInboundClaims = false;
AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
FleetObs.ConfigureLogger("minigeo");
LowMemPdfWriter.EnsureFontResolver();

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog();
builder.WebHost.UseUrls($"http://0.0.0.0:{Environment.GetEnvironmentVariable("PORT") ?? "8080"}");

var conn = Environment.GetEnvironmentVariable("CONNECTION_STRING")
    ?? builder.Configuration.GetConnectionString("DefaultConnection") ?? "Data Source=minigeo.db";
builder.Services.AddDbContext<AppDbContext>(o =>
{
    if (DbUtil.IsPostgres(conn)) o.UseNpgsql(DbUtil.ToNpgsql(conn));
    else o.UseSqlite(conn);
});
builder.Services.AddScoped<IGeoService, GeoService>();
builder.Services.AddScoped<ILogisticsService, LogisticsService>();
builder.Services.AddScoped<IDealerLocatorService, DealerLocatorService>();
builder.Services.AddScoped<IGeoExportService, GeoExportService>();
builder.Services.AddHttpClient();

var ssoAuthority = Environment.GetEnvironmentVariable("SSO_AUTHORITY")?.Trim().TrimEnd('/');
if (string.IsNullOrWhiteSpace(ssoAuthority))
{
    if (builder.Environment.IsProduction())
        throw new InvalidOperationException("SSO_AUTHORITY chưa được cấu hình (bắt buộc ở môi trường Production).");
    ssoAuthority = "https://minisso-pw2f.onrender.com"; // chỉ dùng cho Development
}
var ssoClientSecret = Environment.GetEnvironmentVariable("SSO_CLIENT_SECRET") ?? "";
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
{
    o.Authority = ssoAuthority;
    o.RequireHttpsMetadata = ssoAuthority.StartsWith("https");
    o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidIssuer = ssoAuthority,
        ValidateAudience = false,
        ValidateLifetime = true,
        NameClaimType = "name",
        RoleClaimType = "role"
    };
    o.Events = new JwtBearerEvents
    {
        OnMessageReceived = ctx =>
        {
            if (string.IsNullOrEmpty(ctx.Token) && ctx.Request.Cookies.TryGetValue("vc_access_token", out var cookieToken))
                ctx.Token = cookieToken;
            return Task.CompletedTask;
        }
    };
});
static bool IsAnonymousPath(PathString p)
{
    var v = p.Value ?? "/";
    if (!v.StartsWith("/api/", StringComparison.OrdinalIgnoreCase) && !v.Equals("/api", StringComparison.OrdinalIgnoreCase))
        return true; // static assets + SPA fallback
    if (v.Equals("/health", StringComparison.OrdinalIgnoreCase) || v.Equals("/healthz", StringComparison.OrdinalIgnoreCase)) return true;
    foreach (var prefix in new[] { "/api/auth/", "/api/v1/auth/", "/api/v1/consent/", "/api/v1/copilot/" })
        if (v.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return true;
    return false;
}

static bool HasValidApiKey(HttpContext http)
{
    if (!http.Request.Headers.TryGetValue("X-Api-Key", out var provided) || string.IsNullOrWhiteSpace(provided.ToString())) return false;
    var keys = (Environment.GetEnvironmentVariable("MINIGEO_API_KEYS") ?? "")
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    var pb = Encoding.UTF8.GetBytes(provided.ToString());
    foreach (var k in keys)
        if (System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(pb, Encoding.UTF8.GetBytes(k))) return true;
    return false;
}

static HttpContext? ResolveHttp(object? resource) => resource switch
{
    HttpContext h => h,
    Microsoft.AspNetCore.Mvc.Filters.FilterContext f => f.HttpContext,
    _ => null
};

var gatePolicy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
    .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
    .RequireAssertion(ctx =>
    {
        var http = ResolveHttp(ctx.Resource);
        if (ctx.User.Identity?.IsAuthenticated == true) return true;
        if (http == null) return false;
        return IsAnonymousPath(http.Request.Path) || HasValidApiKey(http);
    })
    .Build();

var apiWritePolicy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
    .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
    .RequireAssertion(ctx =>
    {
        var http = ResolveHttp(ctx.Resource);
        if (ctx.User.Identity?.IsAuthenticated == true) return true;
        return http != null && HasValidApiKey(http);
    })
    .Build();

// Dữ liệu tham chiếu (cửa khẩu, biểu cước, lead-time, đại lý): tài khoản chỉ có vai trò bên ngoài thì được xem, không được sửa.
var masterWritePolicy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder(apiWritePolicy)
    .RequireAssertion(ctx => !GeoRoles.IsExternal(ctx.User))
    .Build();

builder.Services.AddAuthorization(o =>
{
    o.FallbackPolicy = gatePolicy;
    o.AddPolicy("ApiAccess", gatePolicy);
    o.AddPolicy("ApiMutation", apiWritePolicy);
    o.AddPolicy("MasterWrite", masterWritePolicy);
});

// Whitelist host cụ thể (CORS_ALLOWED_HOSTS, phân tách bằng dấu phẩy) — không cho phép wildcard *.onrender.com.
var AllowedCorsHosts = new HashSet<string>(
    (Environment.GetEnvironmentVariable("CORS_ALLOWED_HOSTS") ?? "")
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
    StringComparer.OrdinalIgnoreCase);
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .SetIsOriginAllowed(origin =>
    {
        if (!Uri.TryCreate(origin, UriKind.Absolute, out var u)) return false;
        var h = u.Host;
        return h.Equals("localhost", StringComparison.OrdinalIgnoreCase)
            || h.Equals("127.0.0.1")
            || (u.Scheme == "https" && AllowedCorsHosts.Contains(h));
    })
    .AllowAnyHeader()
    .AllowAnyMethod()
    .AllowCredentials()));

builder.Services.AddFleetObs();
builder.Services.AddMiniGeoVinaPlatform(conn);
builder.Services.AddVn34ProvinceModule(conn);
builder.Services.AddControllers(o => o.Filters.Add(new Microsoft.AspNetCore.Mvc.Authorization.AuthorizeFilter(gatePolicy)));

var app = builder.Build();

var fwdOptions = new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost
};
fwdOptions.KnownNetworks.Clear();
fwdOptions.KnownProxies.Clear();
app.UseForwardedHeaders(fwdOptions);
app.UseCors();

var isPostgres = DbUtil.IsPostgres(conn);
var seedState = "pending";
string? seedError = null;
if (isPostgres)
{
    app.Lifetime.ApplicationStarted.Register(() =>
    {
        _ = Task.Run(async () =>
        {
            seedState = "running";
            for (var attempt = 1; attempt <= 4; attempt++)
            {
                try
                {
                    using var scope = app.Services.CreateScope();
                    await Seeder.SeedAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>());
                    seedState = "ok";
                    seedError = null;
                    Log.Information("MiniGeo Postgres seed completed on attempt {Attempt}", attempt);
                    break;
                }
                catch (Exception ex)
                {
                    var inner = ex.InnerException ?? ex;
                    seedState = $"error_attempt_{attempt}";
                    seedError = inner is Npgsql.PostgresException pg
                        ? $"PG {pg.SqlState} table={pg.TableName} col={pg.ColumnName} constraint={pg.ConstraintName}: {pg.MessageText}"
                        : $"{inner.GetType().Name}: {(inner.Message.Length > 180 ? inner.Message[..180] : inner.Message)}";
                    Log.Error(ex, "MiniGeo Postgres seed failed (attempt {Attempt}/4)", attempt);
                    if (attempt < 4) await Task.Delay(TimeSpan.FromSeconds(attempt * 3));
                }
            }
        });
    });
}
else
{
    using var scope = app.Services.CreateScope();
    await Seeder.SeedAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    seedState = "ok";
}

app.UseFleetObs();
FleetObs.ReportLicense(ssoAuthority, "minigeo");

app.UseDefaultFiles();
app.UseStaticFiles();
app.UseVinaSsoSilentRefresh();
app.UseAuthentication();
app.Use(MiniGeo.Services.CopilotGate.InvokeAsync);
app.UseAuthorization();

const string FaviconSvg = "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 32 32'><rect width='32' height='32' rx='8' fill='#0369a1'/><text x='16' y='21' text-anchor='middle' fill='white' font-family='sans-serif' font-size='14' font-weight='bold'>MG</text></svg>";
app.MapGet("/favicon.ico", () => Results.Bytes(Encoding.UTF8.GetBytes(FaviconSvg), "image/svg+xml"));

app.MapGet("/healthz", () => "ok").AllowAnonymous();
app.MapGet("/api/seed-status", () => Results.Ok(new
{
    app = "minigeo",
    provider = isPostgres ? "postgres" : "sqlite",
    seedState,
    seedError
})).AllowAnonymous();

// API tham chiếu công khai (dữ liệu hành chính dùng chung cho cả fleet).
app.MapGet("/api/provinces", async (string? region, IGeoService svc) =>
    Results.Ok((await svc.ProvincesAsync(region)).Select(p => new { p.Code, p.Name, p.Kind, p.Region, p.MergedFrom, p.TaxAuthorityCode, p.DefaultZoneCode })));

app.MapGet("/api/province/{code}", async (string code, IGeoService svc) =>
{
    var p = await svc.GetProvinceAsync(code);
    if (p == null) return Results.NotFound(new { error = "Không tìm thấy tỉnh." });
    return Results.Ok(new
    {
        p.Code, p.Name, p.Kind, p.Region, p.MergedFrom, p.TaxAuthorityCode, p.DefaultZoneCode,
        wards = p.Wards.Select(w => new { w.Code, w.Name, w.Kind, w.MergedFrom }),
        oldUnits = p.OldUnits.Select(o => o.OldName)
    });
});

app.MapGet("/api/search", async (string q, IGeoService svc) => Results.Ok(await svc.SearchAsync(q ?? "")));

// Chuyển địa chỉ cũ → mới (sau sáp nhập 2025).
app.MapGet("/api/convert", async (string old, IGeoService svc) =>
{
    var r = await svc.ConvertAsync(old ?? "");
    return r.ok ? Results.Ok(new { r.oldCode, r.oldName, newCode = r.newCode, newProvince = r.newProvince, r.kind, r.region, note = r.msg })
                : Results.NotFound(new { error = r.msg });
});

app.MapPost("/api/v1/auth/workspace-session", (
    GeoWorkspaceReq req,
    HttpContext http,
    IDataProtectionProvider dp) =>
{
    // Ngoài Development không cho tự khai vai trò: chỉ trả vai trò thật của phiên SSO.
    if (!app.Environment.IsDevelopment())
    {
        var actor = GeoLocatorCopilotPlatformExtensions.ResolveActor(http);
        return Results.Ok(new { ok = true, userId = actor.UserId, fullName = actor.FullName, roles = actor.Roles });
    }
    var role = string.IsNullOrWhiteSpace(req.Role) ? "Điều phối Logistics" : req.Role.Trim();
    var userId = string.IsNullOrWhiteSpace(req.UserId) ? $"geo-{role.ToLowerInvariant().Replace(" ", "-")}" : req.UserId.Trim();
    var fullName = string.IsNullOrWhiteSpace(req.FullName) ? $"Chuyên viên {role}" : req.FullName.Trim();
    var token = GeoLocatorCopilotPlatformExtensions.ProtectSessionCookie(dp, userId, req.Email, fullName, role);
    http.Response.Cookies.Append(GeoLocatorCopilotPlatformExtensions.SessionCookieName, token, new CookieOptions
    {
        HttpOnly = true,
        SameSite = SameSiteMode.Lax,
        Secure = http.Request.IsHttps,
        Path = "/",
        Expires = DateTimeOffset.UtcNow.AddHours(12)
    });
    return Results.Ok(new { ok = true, userId, fullName, role, roles = GeoLocatorCopilotPlatformExtensions.MapRole(role) });
}).AllowAnonymous();

app.MapVinaSsoAuthEndpoints(o =>
{
    o.Authority = ssoAuthority;
    o.LegacyPasswordClientSecret = ssoClientSecret;
});
app.MapControllers();
app.MapVn34ProvinceEndpoints();
app.UseVinaCorePlatform();
app.MapFallbackToFile("index.html");
app.Run();

record GeoWorkspaceReq(string? UserId, string? Email, string? FullName, string? Role);

public static class GeoRoles
{
    // Liệt kê vai nội bộ được phép (danh mục vai của MiniSSO): vai lạ hoặc "service" là bên ngoài.
    private static readonly string[] Internal = ["admin", "superadmin", "systemtenantadmin", "networkadmin", "companyadmin", "manager", "director", "hr", "sales", "accountant", "warehouse", "kho", "dropshipmanager", "user"];

    /// <summary>Tài khoản tự đăng ký ở MiniSSO chưa được quản trị gán tổ chức.</summary>
    private static bool IsUnassigned(ClaimsPrincipal user) => user.Claims.Any(c => c.Type == "tenant" && c.Value.Equals("CHUA-GAN", StringComparison.OrdinalIgnoreCase));

    /// <summary>Đúng khi phiên đăng nhập không có vai nội bộ nào, hoặc tài khoản chưa được gán tổ chức.</summary>
    public static bool IsExternal(ClaimsPrincipal user)
    {
        var roles = user.Claims.Where(c => c.Type is "role" or "roles" or ClaimTypes.Role)
            .SelectMany(c => c.Value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Select(r => r.ToLowerInvariant()).ToList();
        return IsUnassigned(user) || (roles.Count > 0 && !roles.Any(r => Internal.Contains(r)));
    }
}

public partial class Program { }
