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
        => Ok((await svc.ProvincesAsync(region)).Select(p => new
        {
            p.Code, p.Name, p.Kind, p.Region, p.MergedFrom,
            p.Latitude, p.Longitude, p.AreaKm2, p.Population, p.AdminCenter,
            wards = p.Wards.Count
        }));

    [HttpGet("provinces/{code}")]
    public async Task<IActionResult> Province(string code)
    {
        var p = await svc.GetProvinceAsync(code);
        if (p == null) return NotFound(new { error = "Không tìm thấy tỉnh/thành." });
        return Ok(new
        {
            p.Code, p.Name, p.Kind, p.Region, p.MergedFrom,
            p.Latitude, p.Longitude, p.AreaKm2, p.Population, p.AdminCenter, p.BoundaryGeoJson,
            wards = p.Wards.OrderBy(w => w.Name).Select(w => new { w.Code, w.Name, w.Kind, w.OldDistrict, w.MergedFrom, w.Latitude, w.Longitude }),
            oldUnits = p.OldUnits.Select(o => new { o.OldCode, o.OldName })
        });
    }

    [HttpGet("provinces/{code}/boundary")]
    public async Task<IActionResult> Boundary(string code)
    {
        var b = await svc.BoundaryAsync(code);
        return b == null ? NotFound(new { error = "Không tìm thấy ranh giới tỉnh/thành." }) : Ok(b);
    }

    [HttpGet("hierarchy")]
    public async Task<IActionResult> Hierarchy() => Ok(await svc.HierarchyAsync());

    [HttpGet("autocomplete")]
    public async Task<IActionResult> Autocomplete([FromQuery] string q, [FromQuery] int limit = 12)
        => Ok(await svc.AutocompleteAsync(q ?? "", limit));

    [HttpGet("distance")]
    public async Task<IActionResult> Distance([FromQuery] string from, [FromQuery] string to)
    {
        if (string.IsNullOrWhiteSpace(from) || string.IsNullOrWhiteSpace(to))
            return BadRequest(new { error = "Cần truyền mã tỉnh from và to." });
        var res = await svc.DistanceAsync(from.Trim(), to.Trim());
        return res.Ok ? Ok(res) : NotFound(new { error = res.Error });
    }

    [HttpGet("lookup")]
    public async Task<IActionResult> LookupGet([FromQuery] string address)
        => Ok(await svc.LookupAddressAsync(address ?? ""));

    [HttpPost("lookup")]
    public async Task<IActionResult> LookupPost([FromBody] LookupReq req)
        => Ok(await svc.LookupAddressAsync(req?.Address ?? ""));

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
public record LookupReq(string Address);
