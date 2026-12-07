using Microsoft.EntityFrameworkCore;
using MiniGeo.Data;
using MiniGeo.Services;
using Serilog;

AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
FleetObs.ConfigureLogger("minigeo");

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
builder.Services.AddScoped<IGeoExportService, GeoExportService>();
builder.Services.AddFleetObs();
builder.Services.AddControllersWithViews();

var app = builder.Build();
using (var scope = app.Services.CreateScope())
    await Seeder.SeedAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>());

app.UseFleetObs();
FleetObs.ReportLicense(Environment.GetEnvironmentVariable("SSO_AUTHORITY") ?? "https://minisso.onrender.com", "minigeo");

app.UseDefaultFiles();
app.UseStaticFiles();
app.MapGet("/healthz", () => "ok");

// API tham chiếu công khai (dữ liệu hành chính dùng chung cho cả fleet).
app.MapGet("/api/provinces", async (string? region, IGeoService svc) =>
    Results.Ok((await svc.ProvincesAsync(region)).Select(p => new { p.Code, p.Name, p.Kind, p.Region, p.MergedFrom })));

app.MapGet("/api/province/{code}", async (string code, IGeoService svc) =>
{
    var p = await svc.GetProvinceAsync(code);
    if (p == null) return Results.NotFound(new { error = "Không tìm thấy tỉnh." });
    return Results.Ok(new { p.Code, p.Name, p.Kind, p.Region, p.MergedFrom,
        wards = p.Wards.Select(w => new { w.Code, w.Name, w.Kind, w.MergedFrom }),
        oldUnits = p.OldUnits.Select(o => o.OldName) });
});

app.MapGet("/api/search", async (string q, IGeoService svc) => Results.Ok(await svc.SearchAsync(q ?? "")));

// Chuyển địa chỉ cũ → mới (killer feature sau sáp nhập 2025).
app.MapGet("/api/convert", async (string old, IGeoService svc) =>
{
    var r = await svc.ConvertAsync(old ?? "");
    return r.ok ? Results.Ok(new { r.oldName, newProvince = r.newProvince, r.kind, r.region, note = r.msg })
                : Results.NotFound(new { error = r.msg });
});

app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}");
app.MapFallbackToFile("index.html");
app.Run();
