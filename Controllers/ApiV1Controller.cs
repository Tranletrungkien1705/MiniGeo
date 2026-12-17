using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniGeo.Services;

namespace MiniGeo.Controllers;

/// <summary>
/// API JSON cho SPA React. Danh mục hành chính VN sau sáp nhập 2025 (2 cấp: Tỉnh → Phường/Xã) &amp; Hạ tầng Logistics.
/// Dữ liệu tham chiếu công khai (không multi-tenant). Dashboard cache Redis 30s (X-Cache).
/// </summary>
[ApiController]
[Authorize(Policy = "ApiAccess")]
[Route("api/v1")]
[Produces("application/json")]
public class ApiV1Controller(IGeoService svc, ILogisticsService logistics, ICache cache) : ControllerBase
{
    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard()
    {
        const string key = "geo:dash:v2";
        var hit = await cache.GetAsync<DashDto>(key);
        if (hit != null) { Response.Headers["X-Cache"] = "HIT"; return Ok(hit); }

        var d = await svc.DashboardAsync();
        var gates = await logistics.ListBorderGatesAsync(null, null, null, 1, 200);
        var zones = await logistics.ListFreightZonesAsync(null, null, null, 1, 200);
        var lts = await logistics.ListLeadTimesAsync(null, null, null, null, 1, 200);
        var congested = gates.Items.Count(g => g.OperationalState != "NormalOpen");

        var dto = new DashDto(d.Provinces, d.Cities, d.Wards, d.OldMapped, gates.Total, zones.Total, lts.Total, congested);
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
            p.TaxAuthorityCode, p.DefaultZoneCode,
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
            p.Latitude, p.Longitude, p.AreaKm2, p.Population, p.AdminCenter,
            p.TaxAuthorityCode, p.DefaultZoneCode, p.BoundaryGeoJson,
            wards = p.Wards.OrderBy(w => w.Name).Select(w => new
            {
                w.Code, w.Name, w.Kind, w.OldDistrict, w.MergedFrom,
                w.Latitude, w.Longitude, w.IsRemoteOda, w.GeographyTier
            }),
            oldUnits = p.OldUnits.OrderBy(o => o.OldCode).Select(o => new { o.OldCode, o.OldName })
        });
    }

    [HttpGet("provinces/{code}/boundary")]
    public async Task<IActionResult> Boundary(string code)
    {
        var b = await svc.BoundaryAsync(code);
        return b == null ? NotFound(new { error = "Không tìm thấy ranh giới tỉnh/thành." }) : Ok(b);
    }

    [HttpGet("wards")]
    public async Task<IActionResult> Wards(
        [FromQuery] string? provinceCode,
        [FromQuery] string? kind,
        [FromQuery] string? q,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15)
        => Ok(await svc.WardsAsync(provinceCode, kind, q, page, pageSize));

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
    [Authorize(Policy = "ApiMutation")]
    public async Task<IActionResult> LookupPost([FromBody] LookupReq req)
        => Ok(await svc.LookupAddressAsync(req?.Address ?? ""));

    [HttpPost("lookup/batch")]
    [Authorize(Policy = "ApiMutation")]
    public async Task<IActionResult> LookupBatch([FromBody] BatchLookupReq req)
    {
        if (req?.Addresses == null || req.Addresses.Count == 0)
            return BadRequest(new { error = "Cần truyền danh sách addresses." });
        return Ok(await svc.LookupBatchAsync(req.Addresses));
    }

    [HttpGet("search")]
    public async Task<IActionResult> Search([FromQuery] string q)
        => Ok((await svc.SearchAsync(q ?? "")).Select(h => new { h.Type, h.Name, h.Detail, h.Code }));

    // Chuyển đổi địa chỉ tỉnh CŨ (trước 2025) → tỉnh MỚI.
    [HttpGet("convert")]
    public async Task<IActionResult> Convert([FromQuery] string old)
    {
        var r = await svc.ConvertAsync(old ?? "");
        return r.ok
            ? Ok(new
            {
                ok = true, r.oldCode, r.oldName, r.newCode, r.newProvince,
                r.kind, r.region, r.adminCenter, r.taxAuthorityCode, r.defaultZoneCode, r.mergedFrom, note = r.msg
            })
            : NotFound(new { ok = false, error = r.msg });
    }

    [HttpGet("resolver/old-to-new")]
    public async Task<IActionResult> ResolveOldToNew([FromQuery] string? q)
        => Ok(await svc.ResolveOldToNewListAsync(q));

    [HttpGet("resolver/new-to-old/{code}")]
    public async Task<IActionResult> ResolveNewToOld(string code)
    {
        var res = await svc.ResolveNewToOldAsync(code);
        return res == null ? NotFound(new { error = "Không tìm thấy tỉnh/thành 2025." }) : Ok(res);
    }

    // ===== BorderGatePort CRUD & Quick State Toggle =====
    [HttpGet("border-gates")]
    public async Task<IActionResult> ListBorderGates(
        [FromQuery] string? q, [FromQuery] string? gateType, [FromQuery] string? state,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 15)
        => Ok(await logistics.ListBorderGatesAsync(q, gateType, state, page, pageSize));

    [HttpGet("border-gates/{code}")]
    public async Task<IActionResult> GetBorderGate(string code)
    {
        var g = await logistics.GetBorderGateAsync(code);
        return g == null ? NotFound(new { error = "Không tìm thấy cửa khẩu/cảng." }) : Ok(g);
    }

    [HttpPost("border-gates")]
    [Authorize(Policy = "ApiMutation")]
    public async Task<IActionResult> CreateBorderGate([FromBody] BorderGateUpsertDto dto)
    {
        var (ok, err, gate) = await logistics.CreateBorderGateAsync(dto);
        if (!ok) return BadRequest(new { error = err });
        await cache.RemoveByPrefixAsync("geo:");
        return CreatedAtAction(nameof(GetBorderGate), new { code = gate!.Code }, gate);
    }

    [HttpPut("border-gates/{code}")]
    [Authorize(Policy = "ApiMutation")]
    public async Task<IActionResult> UpdateBorderGate(string code, [FromBody] BorderGateUpsertDto dto)
    {
        var (ok, err, gate) = await logistics.UpdateBorderGateAsync(code, dto);
        if (!ok) return err!.Contains("Không tìm thấy") ? NotFound(new { error = err }) : BadRequest(new { error = err });
        await cache.RemoveByPrefixAsync("geo:");
        return Ok(gate);
    }

    [HttpPost("border-gates/{code}/state")]
    [Authorize(Policy = "ApiMutation")]
    public async Task<IActionResult> ToggleBorderGateState(string code, [FromBody] BorderGateStateReq? req)
    {
        var (ok, err, result) = await logistics.ToggleBorderGateStateAsync(code, req ?? new BorderGateStateReq(null));
        if (!ok) return err!.Contains("Không tìm thấy") ? NotFound(new { error = err }) : BadRequest(new { error = err });
        await cache.RemoveByPrefixAsync("geo:");
        return Ok(result);
    }

    [HttpDelete("border-gates/{code}")]
    [Authorize(Policy = "ApiMutation")]
    public async Task<IActionResult> DeleteBorderGate(string code)
    {
        var (ok, err) = await logistics.DeleteBorderGateAsync(code);
        if (!ok) return NotFound(new { error = err });
        await cache.RemoveByPrefixAsync("geo:");
        return Ok(new { deleted = true, code });
    }

    // ===== FreightRateZone CRUD =====
    [HttpGet("freight-zones")]
    public async Task<IActionResult> ListFreightZones(
        [FromQuery] string? q, [FromQuery] string? originRegion, [FromQuery] bool? isActive,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 15)
        => Ok(await logistics.ListFreightZonesAsync(q, originRegion, isActive, page, pageSize));

    [HttpGet("freight-zones/{zoneCode}")]
    public async Task<IActionResult> GetFreightZone(string zoneCode)
    {
        var z = await logistics.GetFreightZoneAsync(zoneCode);
        return z == null ? NotFound(new { error = "Không tìm thấy phân vùng giá cước." }) : Ok(z);
    }

    [HttpPost("freight-zones")]
    [Authorize(Policy = "ApiMutation")]
    public async Task<IActionResult> CreateFreightZone([FromBody] FreightRateZoneDto dto)
    {
        var (ok, err, zone) = await logistics.CreateFreightZoneAsync(dto);
        if (!ok) return BadRequest(new { error = err });
        await cache.RemoveByPrefixAsync("geo:");
        return CreatedAtAction(nameof(GetFreightZone), new { zoneCode = zone!.ZoneCode }, zone);
    }

    [HttpPut("freight-zones/{zoneCode}")]
    [Authorize(Policy = "ApiMutation")]
    public async Task<IActionResult> UpdateFreightZone(string zoneCode, [FromBody] FreightRateZoneDto dto)
    {
        var (ok, err, zone) = await logistics.UpdateFreightZoneAsync(zoneCode, dto);
        if (!ok) return err!.Contains("Không tìm thấy") ? NotFound(new { error = err }) : BadRequest(new { error = err });
        await cache.RemoveByPrefixAsync("geo:");
        return Ok(zone);
    }

    [HttpDelete("freight-zones/{zoneCode}")]
    [Authorize(Policy = "ApiMutation")]
    public async Task<IActionResult> DeleteFreightZone(string zoneCode)
    {
        var (ok, err) = await logistics.DeleteFreightZoneAsync(zoneCode);
        if (!ok) return NotFound(new { error = err });
        await cache.RemoveByPrefixAsync("geo:");
        return Ok(new { deleted = true, zoneCode });
    }

    // ===== LeadTimeMatrix CRUD =====
    [HttpGet("lead-times")]
    public async Task<IActionResult> ListLeadTimes(
        [FromQuery] string? q, [FromQuery] string? origin, [FromQuery] string? dest, [FromQuery] string? serviceLevel,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 15)
        => Ok(await logistics.ListLeadTimesAsync(q, origin, dest, serviceLevel, page, pageSize));

    [HttpGet("lead-times/{id:int}")]
    public async Task<IActionResult> GetLeadTime(int id)
    {
        var m = await logistics.GetLeadTimeAsync(id);
        return m == null ? NotFound(new { error = "Không tìm thấy tuyến lead-time." }) : Ok(m);
    }

    [HttpPost("lead-times")]
    [Authorize(Policy = "ApiMutation")]
    public async Task<IActionResult> CreateLeadTime([FromBody] LeadTimeUpsertDto dto)
    {
        var (ok, err, item) = await logistics.CreateLeadTimeAsync(dto);
        if (!ok) return BadRequest(new { error = err });
        await cache.RemoveByPrefixAsync("geo:");
        return CreatedAtAction(nameof(GetLeadTime), new { id = item!.Id }, item);
    }

    [HttpPut("lead-times/{id:int}")]
    [Authorize(Policy = "ApiMutation")]
    public async Task<IActionResult> UpdateLeadTime(int id, [FromBody] LeadTimeUpsertDto dto)
    {
        var (ok, err, item) = await logistics.UpdateLeadTimeAsync(id, dto);
        if (!ok) return err!.Contains("Không tìm thấy") ? NotFound(new { error = err }) : BadRequest(new { error = err });
        await cache.RemoveByPrefixAsync("geo:");
        return Ok(item);
    }

    [HttpDelete("lead-times/{id:int}")]
    [Authorize(Policy = "ApiMutation")]
    public async Task<IActionResult> DeleteLeadTime(int id)
    {
        var (ok, err) = await logistics.DeleteLeadTimeAsync(id);
        if (!ok) return NotFound(new { error = err });
        await cache.RemoveByPrefixAsync("geo:");
        return Ok(new { deleted = true, id });
    }

    // ===== Freight Cost & Lead-Time Estimator =====
    [HttpPost("logistics/estimate")]
    [Authorize(Policy = "ApiMutation")]
    public async Task<IActionResult> EstimatePost([FromBody] FreightEstimateRequest req)
    {
        var res = await logistics.EstimateAsync(req);
        return res.Ok ? Ok(res) : BadRequest(new { error = res.Error });
    }

    [HttpGet("logistics/estimate")]
    public async Task<IActionResult> EstimateGet(
        [FromQuery] string origin = "20",
        [FromQuery] string dest = "79",
        [FromQuery] string? ward = null,
        [FromQuery] string? gate = null,
        [FromQuery] string service = "Standard",
        [FromQuery] double weight = 10,
        [FromQuery] double l = 40,
        [FromQuery] double w = 30,
        [FromQuery] double h = 25,
        [FromQuery] long cod = 0)
    {
        var res = await logistics.EstimateAsync(new FreightEstimateRequest(origin, dest, ward, gate, service, weight, l, w, h, cod));
        return res.Ok ? Ok(res) : BadRequest(new { error = res.Error });
    }
}

public record DashDto(int Provinces, int Cities, int Wards, int OldMapped, int BorderGates = 0, int FreightZones = 0, int LeadTimes = 0, int CongestedGates = 0);
public record LookupReq(string Address);
public record BatchLookupReq(List<string> Addresses);
