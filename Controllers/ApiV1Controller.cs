using Microsoft.AspNetCore.Mvc;
using MiniGeo.Services;

namespace MiniGeo.Controllers;

/// <summary>
/// API JSON cho SPA React. Danh mục hành chính VN sau sáp nhập 2025 (2 cấp: Tỉnh → Phường/Xã).
/// Dữ liệu tham chiếu công khai (không multi-tenant). Dashboard cache Redis 30s (X-Cache).
/// </summary>
[ApiController]
[Route("api/v1")]
[Produces("application/json")]
public class ApiV1Controller(IGeoService svc, ICache cache) : ControllerBase
{
    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard()
    {
        const string key = "geo:dash";
        var hit = await cache.GetAsync<DashDto>(key);
        if (hit != null) { Response.Headers["X-Cache"] = "HIT"; return Ok(hit); }
        var d = await svc.DashboardAsync();
        var dto = new DashDto(d.Provinces, d.Cities, d.Wards, d.OldMapped);
        await cache.SetAsync(key, dto, TimeSpan.FromSeconds(30));
        Response.Headers["X-Cache"] = "MISS";
        return Ok(dto);
    }

    [HttpGet("provinces")]
    public async Task<IActionResult> Provinces([FromQuery] string? region)
        => Ok((await svc.ProvincesAsync(region)).Select(p => new { p.Code, p.Name, p.Kind, p.Region, p.MergedFrom, wards = p.Wards.Count }));

    [HttpGet("provinces/{code}")]
    public async Task<IActionResult> Province(string code)
    {
        var p = await svc.GetProvinceAsync(code);
        if (p == null) return NotFound(new { error = "Không tìm thấy tỉnh/thành." });
        return Ok(new
        {
            p.Code, p.Name, p.Kind, p.Region, p.MergedFrom,
            wards = p.Wards.OrderBy(w => w.Name).Select(w => new { w.Code, w.Name, w.Kind, w.MergedFrom }),
            oldUnits = p.OldUnits.Select(o => new { o.OldCode, o.OldName })
        });
    }

    [HttpGet("search")]
    public async Task<IActionResult> Search([FromQuery] string q)
        => Ok((await svc.SearchAsync(q ?? "")).Select(h => new { h.Type, h.Name, h.Detail, h.Code }));

    // Chuyển đổi địa chỉ tỉnh CŨ (trước 2025) → tỉnh MỚI.
    [HttpGet("convert")]
    public async Task<IActionResult> Convert([FromQuery] string old)
    {
        var r = await svc.ConvertAsync(old ?? "");
        return r.ok ? Ok(new { ok = true, r.oldName, r.newProvince, r.kind, r.region }) : NotFound(new { ok = false, error = r.msg });
    }
}

public record DashDto(int Provinces, int Cities, int Wards, int OldMapped);
