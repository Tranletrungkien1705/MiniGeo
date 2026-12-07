using Microsoft.AspNetCore.Mvc;
using MiniGeo.Services;

namespace MiniGeo.Controllers;

public class HomeController : Controller
{
    public IActionResult Index([FromServices] IWebHostEnvironment env)
        => PhysicalFile(Path.Combine(env.WebRootPath, "index.html"), "text/html; charset=utf-8");
}

public class LegacyController(IGeoService svc) : Controller
{
    public async Task<IActionResult> Index() { ViewBag.Dash = await svc.DashboardAsync(); return View("~/Views/Home/Index.cshtml"); }
}

public class ProvinceController(IGeoService svc) : Controller
{
    public async Task<IActionResult> Index(string? region, string? q)
    {
        ViewBag.Region = region; ViewBag.Q = q;
        if (!string.IsNullOrWhiteSpace(q)) ViewBag.Hits = await svc.SearchAsync(q);
        return View(await svc.ProvincesAsync(region));
    }

    public async Task<IActionResult> Detail(string id)
    {
        var p = await svc.GetProvinceAsync(id);
        return p == null ? NotFound() : View(p);
    }
}

public class MapController(IGeoService svc) : Controller
{
    public async Task<IActionResult> Index(string? old)
    {
        if (!string.IsNullOrWhiteSpace(old)) ViewBag.Result = await svc.ConvertAsync(old);
        ViewBag.Old = old;
        return View();
    }
}
