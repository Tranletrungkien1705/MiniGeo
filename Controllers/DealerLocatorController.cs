using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniGeo.Services;

namespace MiniGeo.Controllers;

[ApiController]
[Authorize(Policy = "ApiAccess")]
[Route("api/v1/dealer-locator")]
[Produces("application/json")]
public sealed class DealerLocatorController(IDealerLocatorService svc, ICache cache) : ControllerBase
{
    [HttpGet("dealers")]
    public async Task<IActionResult> ListDealers(
        [FromQuery] string? q = null,
        [FromQuery] string? provinceCode = null,
        [FromQuery] string? tier = null,
        [FromQuery] string? service = null,
        [FromQuery] bool? activeOnly = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15,
        [FromQuery] string? province = null,
        [FromQuery] string? serviceType = null,
        [FromQuery] double? lat = null,
        [FromQuery] double? lng = null,
        [FromQuery] double? radiusKm = null)
    {
        var effectiveProvince = !string.IsNullOrWhiteSpace(province) ? province : provinceCode;
        var effectiveService = !string.IsNullOrWhiteSpace(serviceType) ? serviceType : service;
        var (items, total, p, ps, tp) = await svc.ListDealersAsync(
            q, effectiveProvince, tier, effectiveService, activeOnly, page, pageSize, lat, lng, radiusKm);
        return Ok(new { items, total, page = p, pageSize = ps, totalPages = tp });
    }

    [HttpGet("nearest")]
    public async Task<IActionResult> Nearest(
        [FromQuery] double? lat = null,
        [FromQuery] double? lng = null,
        [FromQuery] string? provinceCode = null,
        [FromQuery] string? tier = null,
        [FromQuery] string? service = null,
        [FromQuery] double? maxDistanceKm = null,
        [FromQuery] int limit = 5,
        [FromQuery] string? province = null,
        [FromQuery] string? serviceType = null,
        [FromQuery] double? radiusKm = null)
    {
        var effectiveProvince = !string.IsNullOrWhiteSpace(province) ? province : provinceCode;
        var effectiveService = !string.IsNullOrWhiteSpace(serviceType) ? serviceType : service;
        var effectiveRadius = radiusKm ?? maxDistanceKm;
        return Ok(await svc.FindNearestAsync(lat, lng, effectiveProvince, tier, effectiveService, effectiveRadius, limit));
    }

    [HttpPost("dealers")]
    [Authorize(Policy = "MasterWrite")]
    public async Task<IActionResult> CreateDealer([FromBody] DealerUpsertDto dto)
    {
        var (ok, err, dealer) = await svc.CreateDealerAsync(dto);
        if (!ok) return BadRequest(new { error = err });
        await cache.RemoveByPrefixAsync("geo:");
        return Ok(new { ok = true, dealer });
    }

    [HttpPut("dealers/{id:int}")]
    [Authorize(Policy = "MasterWrite")]
    public async Task<IActionResult> UpdateDealer(int id, [FromBody] DealerUpsertDto dto)
    {
        var (ok, err, dealer) = await svc.UpdateDealerAsync(id, dto);
        if (!ok) return err?.Contains("Không tìm thấy") == true ? NotFound(new { error = err }) : BadRequest(new { error = err });
        await cache.RemoveByPrefixAsync("geo:");
        return Ok(new { ok = true, dealer });
    }

    [HttpDelete("dealers/{id:int}")]
    [Authorize(Policy = "MasterWrite")]
    public async Task<IActionResult> DeleteDealer(int id)
    {
        var (ok, err) = await svc.DeleteDealerAsync(id);
        if (!ok) return NotFound(new { error = err });
        await cache.RemoveByPrefixAsync("geo:");
        return Ok(new { ok = true });
    }

    [HttpGet("inquiries")]
    public async Task<IActionResult> ListInquiries([FromQuery] string? q = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 15)
    {
        var (items, total, p, ps, tp) = await svc.ListInquiriesAsync(q, page, pageSize);
        if (GeoRoles.IsExternal(User)) // tên và số điện thoại khách của đại lý khác không được lộ
            foreach (var i in items) { i.CustomerName = "Khách đã ẩn tên"; i.CustomerPhone = "••••"; i.Note = null; i.Latitude = i.Longitude = 0; }
        return Ok(new { items, total, page = p, pageSize = ps, totalPages = tp });
    }

    [HttpPost("inquiries")]
    [Authorize(Policy = "ApiMutation")]
    public async Task<IActionResult> CreateInquiry([FromBody] DealerInquiryCreateDto dto)
    {
        var (ok, err, inquiry) = await svc.CreateInquiryAsync(dto);
        if (!ok) return BadRequest(new { error = err });
        return Ok(new { ok = true, inquiry });
    }
}
