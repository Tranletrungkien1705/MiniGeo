using Microsoft.EntityFrameworkCore;
using MiniGeo.Data;
using MiniGeo.Models;

namespace MiniGeo.Services;

public record DealerUpsertDto(
    string Code,
    string Name,
    string? DealerTier,
    string? Brand,
    string ProvinceCode,
    string? DistrictOrWard,
    string? Address,
    double Latitude,
    double Longitude,
    string? Services,
    string? OperatingHours,
    string? Hotline,
    string? Email,
    double GeoFenceRadiusKm = 15.0,
    bool FlagActive = true);

public record DealerInquiryCreateDto(
    string CustomerName,
    string CustomerPhone,
    string? ProductOrVehicle,
    string? ServiceType,
    double? Latitude,
    double? Longitude,
    int? DealerId,
    string? Note);

public record NearestDealerResult(
    DealerLocation Dealer,
    double DistanceKm,
    bool WithinGeoFence);

public record NearestDealerResponse(
    double OriginLat,
    double OriginLng,
    string OriginLabel,
    int TotalMatched,
    List<NearestDealerResult> Items);

public interface IDealerLocatorService
{
    Task<(IReadOnlyList<DealerLocation> Items, int Total, int Page, int PageSize, int TotalPages)> ListDealersAsync(
        string? q, string? provinceCode, string? tier, string? service, bool? activeOnly, int page, int pageSize,
        double? lat = null, double? lng = null, double? radiusKm = null);
    Task<NearestDealerResponse> FindNearestAsync(
        double? lat, double? lng, string? provinceCode, string? tier, string? service, double? maxDistanceKm, int limit = 5);
    Task<DealerLocation?> GetDealerAsync(int id);
    Task<(bool ok, string? error, DealerLocation? dealer)> CreateDealerAsync(DealerUpsertDto dto);
    Task<(bool ok, string? error, DealerLocation? dealer)> UpdateDealerAsync(int id, DealerUpsertDto dto);
    Task<(bool ok, string? error)> DeleteDealerAsync(int id);
    Task<(IReadOnlyList<DealerInquiryLog> Items, int Total, int Page, int PageSize, int TotalPages)> ListInquiriesAsync(string? q, int page, int pageSize);
    Task<(bool ok, string? error, DealerInquiryLog? inquiry)> CreateInquiryAsync(DealerInquiryCreateDto dto);
}

public sealed class DealerLocatorService(AppDbContext db) : IDealerLocatorService
{
    private static int NormalizePageSize(int s) => s is 15 or 25 or 50 ? s : 15;

    public static double HaversineKm(double lat1, double lng1, double lat2, double lng2)
    {
        const double EarthRadiusKm = 6371.0;
        var dLat = (lat2 - lat1) * (Math.PI / 180.0);
        var dLng = (lng2 - lng1) * (Math.PI / 180.0);
        var rLat1 = lat1 * (Math.PI / 180.0);
        var rLat2 = lat2 * (Math.PI / 180.0);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(rLat1) * Math.Cos(rLat2) * Math.Sin(dLng / 2) * Math.Sin(dLng / 2);
        var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(Math.Max(0, 1 - a)));
        return Math.Round(EarthRadiusKm * c, 2);
    }

    internal static bool MatchesProvince(DealerLocation d, string? province)
    {
        if (string.IsNullOrWhiteSpace(province)) return true;
        var p = province.Trim();
        return d.ProvinceCode.Equals(p, StringComparison.OrdinalIgnoreCase)
            || d.ProvinceName.Contains(p, StringComparison.OrdinalIgnoreCase)
            || d.DistrictOrWard.Contains(p, StringComparison.OrdinalIgnoreCase)
            || d.Address.Contains(p, StringComparison.OrdinalIgnoreCase);
    }

    private static bool MatchesService(DealerLocation d, string? service)
    {
        if (string.IsNullOrWhiteSpace(service)) return true;
        var s = service.Trim();
        if (s.Equals("3S", StringComparison.OrdinalIgnoreCase)) return d.Is3S;
        if (s.Equals("Showroom", StringComparison.OrdinalIgnoreCase)) return d.HasShowroom;
        if (s.Equals("BodyPaint", StringComparison.OrdinalIgnoreCase)
            || s.Equals("Body-Paint", StringComparison.OrdinalIgnoreCase)
            || s.Equals("Đồng sơn", StringComparison.OrdinalIgnoreCase)) return d.HasBodyPaint;
        return d.Services.Contains(s, StringComparison.OrdinalIgnoreCase)
            || d.DealerTier.Equals(s, StringComparison.OrdinalIgnoreCase);
    }

    public async Task<(IReadOnlyList<DealerLocation> Items, int Total, int Page, int PageSize, int TotalPages)> ListDealersAsync(
        string? q, string? provinceCode, string? tier, string? service, bool? activeOnly, int page, int pageSize,
        double? lat = null, double? lng = null, double? radiusKm = null)
    {
        var query = (await db.DealerLocations.AsNoTracking().OrderBy(d => d.Code).ToListAsync())
            .Where(d =>
                (!activeOnly.HasValue || d.FlagActive == activeOnly.Value) &&
                MatchesProvince(d, provinceCode) &&
                (string.IsNullOrWhiteSpace(tier) || d.DealerTier.Equals(tier.Trim(), StringComparison.OrdinalIgnoreCase)) &&
                MatchesService(d, service) &&
                (string.IsNullOrWhiteSpace(q) ||
                 d.Code.Contains(q.Trim(), StringComparison.OrdinalIgnoreCase) ||
                 d.Name.Contains(q.Trim(), StringComparison.OrdinalIgnoreCase) ||
                 d.ProvinceName.Contains(q.Trim(), StringComparison.OrdinalIgnoreCase) ||
                 d.DistrictOrWard.Contains(q.Trim(), StringComparison.OrdinalIgnoreCase) ||
                 d.Address.Contains(q.Trim(), StringComparison.OrdinalIgnoreCase) ||
                 d.Hotline.Contains(q.Trim(), StringComparison.OrdinalIgnoreCase)));

        if (lat.HasValue && lng.HasValue)
        {
            var withDist = query.Select(d =>
            {
                var dist = HaversineKm(lat.Value, lng.Value, d.Latitude, d.Longitude);
                d.DistanceKm = dist;
                d.WithinGeoFence = dist <= d.GeoFenceRadiusKm;
                return d;
            });
            if (radiusKm.HasValue && radiusKm.Value > 0)
                withDist = withDist.Where(d => d.DistanceKm <= radiusKm.Value);
            query = withDist.OrderBy(d => d.DistanceKm).ThenBy(d => d.Is3S ? 0 : 1);
        }

        var all = query.ToList();
        var ps = NormalizePageSize(pageSize);
        var total = all.Count;
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)ps));
        var safePage = Math.Clamp(page, 1, totalPages);
        var items = all.Skip((safePage - 1) * ps).Take(ps).ToList();
        return (items, total, safePage, ps, totalPages);
    }

    public async Task<NearestDealerResponse> FindNearestAsync(
        double? lat, double? lng, string? provinceCode, string? tier, string? service, double? maxDistanceKm, int limit = 5)
    {
        double originLat = lat ?? 21.0285;
        double originLng = lng ?? 105.8542;
        string originLabel = "Hà Nội (Mặc định)";

        if (lat.HasValue && lng.HasValue)
        {
            originLabel = $"GPS ({originLat:0.####}, {originLng:0.####})";
        }
        else if (!string.IsNullOrWhiteSpace(provinceCode) && !lat.HasValue && !lng.HasValue)
        {
            var pvKey = provinceCode.Trim();
            var prov = await db.Provinces.AsNoTracking()
                .FirstOrDefaultAsync(p => p.Code == pvKey || p.Name.ToLower().Contains(pvKey.ToLower()));
            if (prov != null && prov.Latitude.HasValue && prov.Longitude.HasValue)
            {
                originLat = prov.Latitude.Value;
                originLng = prov.Longitude.Value;
                originLabel = $"{prov.Name} ({prov.Code})";
            }
        }

        var dealers = await db.DealerLocations.AsNoTracking().Where(d => d.FlagActive).ToListAsync();
        var filtered = dealers
            .Where(d =>
                MatchesProvince(d, provinceCode) &&
                (string.IsNullOrWhiteSpace(tier) || d.DealerTier.Equals(tier.Trim(), StringComparison.OrdinalIgnoreCase)) &&
                MatchesService(d, service))
            .Select(d =>
            {
                var dist = HaversineKm(originLat, originLng, d.Latitude, d.Longitude);
                d.DistanceKm = dist;
                d.WithinGeoFence = dist <= d.GeoFenceRadiusKm;
                return new NearestDealerResult(d, dist, dist <= d.GeoFenceRadiusKm);
            })
            .Where(x => !maxDistanceKm.HasValue || maxDistanceKm.Value <= 0 || x.DistanceKm <= maxDistanceKm.Value)
            .OrderBy(x => x.DistanceKm)
            .ThenBy(x => x.Dealer.DealerTier == "3S" ? 0 : 1)
            .ToList();

        var cap = Math.Clamp(limit, 1, 100);
        return new NearestDealerResponse(originLat, originLng, originLabel, filtered.Count, filtered.Take(cap).ToList());
    }

    public Task<DealerLocation?> GetDealerAsync(int id)
        => db.DealerLocations.AsNoTracking().FirstOrDefaultAsync(d => d.Id == id);

    public async Task<(bool ok, string? error, DealerLocation? dealer)> CreateDealerAsync(DealerUpsertDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Code) || string.IsNullOrWhiteSpace(dto.Name))
            return (false, "Cần mã đại lý Code và Tên đại lý.", null);

        var code = dto.Code.Trim().ToUpperInvariant();
        if (await db.DealerLocations.AnyAsync(d => d.Code == code))
            return (false, $"Mã đại lý {code} đã tồn tại.", null);

        var provinceCode = dto.ProvinceCode?.Trim();
        if (string.IsNullOrWhiteSpace(provinceCode))
            return (false, "Cần mã Tỉnh/TP (ProvinceCode).", null);

        var prov = await db.Provinces.AsNoTracking().FirstOrDefaultAsync(p => p.Code == provinceCode);
        var item = new DealerLocation
        {
            Code = code,
            Name = dto.Name.Trim(),
            DealerTier = string.IsNullOrWhiteSpace(dto.DealerTier) ? "3S" : dto.DealerTier.Trim(),
            Brand = string.IsNullOrWhiteSpace(dto.Brand) ? "Hyundai" : dto.Brand.Trim(),
            ProvinceCode = provinceCode,
            ProvinceName = prov?.Name ?? provinceCode,
            DistrictOrWard = dto.DistrictOrWard?.Trim() ?? "",
            Address = dto.Address?.Trim() ?? "",
            Latitude = dto.Latitude == 0 ? (prov?.Latitude ?? 21.0285) : dto.Latitude,
            Longitude = dto.Longitude == 0 ? (prov?.Longitude ?? 105.8542) : dto.Longitude,
            Services = string.IsNullOrWhiteSpace(dto.Services) ? "Sales, Service, SpareParts" : dto.Services.Trim(),
            OperatingHours = string.IsNullOrWhiteSpace(dto.OperatingHours) ? "08:00 - 18:00" : dto.OperatingHours.Trim(),
            Hotline = dto.Hotline?.Trim() ?? "",
            Email = dto.Email?.Trim() ?? "",
            GeoFenceRadiusKm = dto.GeoFenceRadiusKm > 0 ? dto.GeoFenceRadiusKm : 15.0,
            FlagActive = dto.FlagActive,
            CreatedAt = DateTime.UtcNow
        };
        db.DealerLocations.Add(item);
        await db.SaveChangesAsync();
        return (true, null, item);
    }

    public async Task<(bool ok, string? error, DealerLocation? dealer)> UpdateDealerAsync(int id, DealerUpsertDto dto)
    {
        var item = await db.DealerLocations.FirstOrDefaultAsync(d => d.Id == id);
        if (item == null) return (false, "Không tìm thấy đại lý.", null);
        if (string.IsNullOrWhiteSpace(dto.Name)) return (false, "Cần Tên đại lý.", null);

        var provinceCode = dto.ProvinceCode?.Trim();
        var prov = !string.IsNullOrWhiteSpace(provinceCode)
            ? await db.Provinces.AsNoTracking().FirstOrDefaultAsync(p => p.Code == provinceCode)
            : null;
        item.Name = dto.Name.Trim();
        if (!string.IsNullOrWhiteSpace(dto.DealerTier)) item.DealerTier = dto.DealerTier.Trim();
        if (!string.IsNullOrWhiteSpace(dto.Brand)) item.Brand = dto.Brand.Trim();
        if (!string.IsNullOrWhiteSpace(provinceCode))
        {
            item.ProvinceCode = provinceCode;
            item.ProvinceName = prov?.Name ?? item.ProvinceCode;
        }
        item.DistrictOrWard = dto.DistrictOrWard?.Trim() ?? item.DistrictOrWard;
        item.Address = dto.Address?.Trim() ?? item.Address;
        if (dto.Latitude != 0) item.Latitude = dto.Latitude;
        if (dto.Longitude != 0) item.Longitude = dto.Longitude;
        if (!string.IsNullOrWhiteSpace(dto.Services)) item.Services = dto.Services.Trim();
        if (!string.IsNullOrWhiteSpace(dto.OperatingHours)) item.OperatingHours = dto.OperatingHours.Trim();
        item.Hotline = dto.Hotline?.Trim() ?? item.Hotline;
        item.Email = dto.Email?.Trim() ?? item.Email;
        if (dto.GeoFenceRadiusKm > 0) item.GeoFenceRadiusKm = dto.GeoFenceRadiusKm;
        item.FlagActive = dto.FlagActive;
        await db.SaveChangesAsync();
        return (true, null, item);
    }

    public async Task<(bool ok, string? error)> DeleteDealerAsync(int id)
    {
        var item = await db.DealerLocations.FirstOrDefaultAsync(d => d.Id == id);
        if (item == null) return (false, "Không tìm thấy đại lý.");
        db.DealerLocations.Remove(item);
        await db.SaveChangesAsync();
        return (true, null);
    }

    public async Task<(IReadOnlyList<DealerInquiryLog> Items, int Total, int Page, int PageSize, int TotalPages)> ListInquiriesAsync(string? q, int page, int pageSize)
    {
        var all = (await db.DealerInquiryLogs.AsNoTracking().OrderByDescending(i => i.Id).ToListAsync())
            .Where(i => string.IsNullOrWhiteSpace(q) ||
                        i.RequestCode.Contains(q.Trim(), StringComparison.OrdinalIgnoreCase) ||
                        i.CustomerName.Contains(q.Trim(), StringComparison.OrdinalIgnoreCase) ||
                        i.DealerCode.Contains(q.Trim(), StringComparison.OrdinalIgnoreCase) ||
                        i.ProductOrVehicle.Contains(q.Trim(), StringComparison.OrdinalIgnoreCase))
            .ToList();
        var ps = NormalizePageSize(pageSize);
        var total = all.Count;
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)ps));
        var safePage = Math.Clamp(page, 1, totalPages);
        return (all.Skip((safePage - 1) * ps).Take(ps).ToList(), total, safePage, ps, totalPages);
    }

    public async Task<(bool ok, string? error, DealerInquiryLog? inquiry)> CreateInquiryAsync(DealerInquiryCreateDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.CustomerName) || string.IsNullOrWhiteSpace(dto.CustomerPhone))
            return (false, "Cần Họ tên và SĐT khách hàng.", null);

        var originLat = dto.Latitude ?? 21.0285;
        var originLng = dto.Longitude ?? 105.8542;

        DealerLocation? dealer = null;
        if (dto.DealerId.HasValue && dto.DealerId.Value > 0)
            dealer = await db.DealerLocations.AsNoTracking().FirstOrDefaultAsync(d => d.Id == dto.DealerId.Value);

        if (dealer == null)
        {
            var nearest = await FindNearestAsync(originLat, originLng, null, null, null, null, 1);
            dealer = nearest.Items.FirstOrDefault()?.Dealer;
        }
        if (dealer == null) return (false, "Không tìm thấy đại lý phù hợp.", null);

        var dist = HaversineKm(originLat, originLng, dealer.Latitude, dealer.Longitude);
        var item = new DealerInquiryLog
        {
            RequestCode = $"DLQ-{DateTime.UtcNow:yyMMddHHmmss}-{Random.Shared.Next(10, 99)}",
            DealerId = dealer.Id,
            DealerCode = dealer.Code,
            CustomerName = dto.CustomerName.Trim(),
            CustomerPhone = dto.CustomerPhone.Trim(),
            ProductOrVehicle = string.IsNullOrWhiteSpace(dto.ProductOrVehicle) ? "Hyundai Creta / Santa Fe" : dto.ProductOrVehicle.Trim(),
            ServiceType = string.IsNullOrWhiteSpace(dto.ServiceType) ? "TestDrive" : dto.ServiceType.Trim(),
            Latitude = originLat,
            Longitude = originLng,
            DistanceKm = dist,
            Status = "MATCHED",
            Note = dto.Note?.Trim(),
            CreatedAt = DateTime.UtcNow
        };
        db.DealerInquiryLogs.Add(item);
        await db.SaveChangesAsync();
        return (true, null, item);
    }
}
