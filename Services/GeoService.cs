using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MiniGeo.Data;
using MiniGeo.Models;

namespace MiniGeo.Services;

public record SearchHit(string Type, string Name, string Detail, string? Code);
public record ConvertResult(bool ok, string msg, string? oldName, string? newProvince, string? kind, string? region);
public record GeoDash(int Provinces, int Cities, int Wards, int OldMapped, List<Province> ByRegionSample);
public record DistanceResult(bool Ok, string? Error, string? FromCode, string? FromName, double FromLat, double FromLng, string? ToCode, string? ToName, double ToLat, double ToLng, double DistanceKm, string Bearing, double EstimatedHours);
public record AddressLookupResult(bool Ok, string Input, string? CanonicalAddress, string? Country, string? Region, string? ProvinceCode, string? ProvinceName, string? WardName, string? OldDistrict, string? Note, double? Latitude, double? Longitude);

public interface IGeoService
{
    Task<List<Province>> ProvincesAsync(string? region);
    Task<Province?> GetProvinceAsync(string code);
    Task<List<SearchHit>> SearchAsync(string q);
    Task<ConvertResult> ConvertAsync(string oldProvince);
    Task<GeoDash> DashboardAsync();
    Task<object> HierarchyAsync();
    Task<List<object>> AutocompleteAsync(string q, int limit = 12);
    Task<DistanceResult> DistanceAsync(string fromCode, string toCode);
    Task<object?> BoundaryAsync(string code);
    Task<AddressLookupResult> LookupAddressAsync(string rawAddress);
}

public class GeoService(AppDbContext db) : IGeoService
{
    public Task<List<Province>> ProvincesAsync(string? region)
    {
        var q = db.Provinces.Include(p => p.Wards).AsQueryable();
        if (!string.IsNullOrWhiteSpace(region)) q = q.Where(p => p.Region == region);
        return q.OrderBy(p => p.Kind == "Tỉnh").ThenBy(p => p.Name).ToListAsync();
    }

    public Task<Province?> GetProvinceAsync(string code) =>
        db.Provinces.Include(p => p.Wards).Include(p => p.OldUnits).FirstOrDefaultAsync(p => p.Code == code);

    public async Task<List<SearchHit>> SearchAsync(string q)
    {
        q = (q ?? "").Trim();
        if (q.Length < 1) return new();
        var pat = $"%{q}%";
        var hits = new List<SearchHit>();
        foreach (var p in await db.Provinces.Where(p => EF.Functions.Like(p.Name, pat) || EF.Functions.Like(p.Code, pat)).Take(12).ToListAsync())
            hits.Add(new SearchHit("Tỉnh/TP", p.Name, $"{p.Kind} · Vùng {p.Region}", p.Code));
        foreach (var w in await db.Wards.Include(x => x.Province).Where(w => EF.Functions.Like(w.Name, pat) || (w.OldDistrict != null && EF.Functions.Like(w.OldDistrict, pat))).Take(12).ToListAsync())
            hits.Add(new SearchHit("Phường/Xã", w.Name, $"{w.Kind} · {w.Province?.Name}" + (w.OldDistrict != null ? $" (trước: {w.OldDistrict})" : ""), w.Province?.Code));
        foreach (var o in await db.OldProvinces.Include(x => x.NewProvince).Where(o => EF.Functions.Like(o.OldName, pat)).Take(12).ToListAsync())
            if (!string.Equals(o.OldName, o.NewProvince?.Name, StringComparison.OrdinalIgnoreCase))
                hits.Add(new SearchHit("Tỉnh cũ", o.OldName, $"→ nay thuộc {o.NewProvince?.Name}", o.NewProvince?.Code));
        return hits;
    }

    // Chuyển đổi tên tỉnh CŨ → đơn vị MỚI sau sáp nhập.
    public async Task<ConvertResult> ConvertAsync(string oldProvince)
    {
        oldProvince = (oldProvince ?? "").Trim();
        if (oldProvince.Length < 1) return new(false, "Nhập tên tỉnh/thành cũ.", null, null, null, null);
        var norm = oldProvince.Replace("Tỉnh ", "", StringComparison.OrdinalIgnoreCase)
            .Replace("Thành phố ", "", StringComparison.OrdinalIgnoreCase)
            .Replace("TP.", "", StringComparison.OrdinalIgnoreCase)
            .Replace("TP ", "", StringComparison.OrdinalIgnoreCase).Trim();
        var pat = $"%{norm}%";
        var all = await db.OldProvinces.Include(x => x.NewProvince).Where(x => EF.Functions.Like(x.OldName, pat)).ToListAsync();
        var o = all.FirstOrDefault(x => string.Equals(x.OldName, norm, StringComparison.OrdinalIgnoreCase))
             ?? all.FirstOrDefault()
             ?? (await db.OldProvinces.Include(x => x.NewProvince).ToListAsync())
                 .FirstOrDefault(x => norm.Contains(x.OldName, StringComparison.OrdinalIgnoreCase));
        if (o?.NewProvince == null) return new(false, $"Không tìm thấy tỉnh cũ \"{oldProvince}\".", oldProvince, null, null, null);
        var np = o.NewProvince;
        var msg = string.Equals(o.OldName, np.Name, StringComparison.OrdinalIgnoreCase)
            ? "Đơn vị giữ nguyên sau sáp nhập."
            : $"Đã sáp nhập vào {np.Name}.";
        return new(true, msg, o.OldName, np.Name, np.Kind, np.Region);
    }

    public async Task<GeoDash> DashboardAsync()
    {
        var all = await db.Provinces.ToListAsync();
        return new GeoDash(
            all.Count,
            all.Count(p => p.Kind.Contains("Thành phố")),
            await db.Wards.CountAsync(),
            await db.OldProvinces.CountAsync(),
            all.OrderBy(p => p.Region).ThenBy(p => p.Name).ToList());
    }

    public async Task<object> HierarchyAsync()
    {
        var provinces = await db.Provinces.Include(p => p.Wards).Include(p => p.OldUnits)
            .OrderBy(p => p.Region).ThenBy(p => p.Kind == "Tỉnh").ThenBy(p => p.Name).ToListAsync();

        var regions = new[] { "Bắc", "Trung", "Nam" }.Select(reg => new
        {
            region = reg,
            provinceCount = provinces.Count(p => p.Region == reg),
            wardCount = provinces.Where(p => p.Region == reg).Sum(p => p.Wards.Count),
            provinces = provinces.Where(p => p.Region == reg).Select(p => new
            {
                p.Code,
                p.Name,
                p.Kind,
                p.AdminCenter,
                p.Latitude,
                p.Longitude,
                p.AreaKm2,
                p.Population,
                p.MergedFrom,
                wardsCount = p.Wards.Count,
                oldUnits = p.OldUnits.Select(o => o.OldName).ToList(),
                wards = p.Wards.OrderBy(w => w.Name).Select(w => new
                {
                    w.Code, w.Name, w.Kind, w.OldDistrict, w.MergedFrom, w.Latitude, w.Longitude
                }).ToList()
            }).ToList()
        }).ToList();

        return new
        {
            country = "Việt Nam",
            countryCode = "VN",
            model = "2 cấp (Quốc gia → Tỉnh/TP → Phường/Xã/Đặc khu)",
            totalProvinces = provinces.Count,
            totalWards = provinces.Sum(p => p.Wards.Count),
            regions
        };
    }

    public async Task<List<object>> AutocompleteAsync(string q, int limit = 12)
    {
        q = (q ?? "").Trim();
        if (q.Length < 1) return new();
        var pat = $"%{q}%";
        var res = new List<object>();

        var provs = await db.Provinces.Where(p => EF.Functions.Like(p.Name, pat) || EF.Functions.Like(p.Code, pat))
            .OrderBy(p => p.Name).Take(limit).ToListAsync();
        foreach (var p in provs)
        {
            res.Add(new
            {
                level = "Province",
                code = p.Code,
                label = p.Name,
                fullAddress = $"{p.Name}, Việt Nam",
                subLabel = $"{p.Kind} · Vùng {p.Region}",
                lat = p.Latitude,
                lng = p.Longitude
            });
        }

        var wards = await db.Wards.Include(w => w.Province)
            .Where(w => EF.Functions.Like(w.Name, pat) || (w.OldDistrict != null && EF.Functions.Like(w.OldDistrict, pat)))
            .OrderBy(w => w.Name).Take(limit).ToListAsync();
        foreach (var w in wards)
        {
            res.Add(new
            {
                level = "Ward",
                code = w.Province?.Code ?? w.Code,
                wardCode = w.Code,
                label = w.Name,
                fullAddress = $"{w.Name}, {w.Province?.Name}, Việt Nam",
                subLabel = $"{w.Kind} · {w.Province?.Name}" + (w.OldDistrict != null ? $" (trước: {w.OldDistrict})" : ""),
                lat = w.Latitude ?? w.Province?.Latitude,
                lng = w.Longitude ?? w.Province?.Longitude
            });
        }

        var olds = await db.OldProvinces.Include(o => o.NewProvince)
            .Where(o => EF.Functions.Like(o.OldName, pat)).Take(limit).ToListAsync();
        foreach (var o in olds)
        {
            if (o.NewProvince == null) continue;
            if (string.Equals(o.OldName, o.NewProvince.Name, StringComparison.OrdinalIgnoreCase)) continue;
            res.Add(new
            {
                level = "OldProvince",
                code = o.NewProvince.Code,
                label = $"{o.OldName} (cũ)",
                fullAddress = $"{o.NewProvince.Name}, Việt Nam",
                subLabel = $"Sáp nhập → {o.NewProvince.Name}",
                lat = o.NewProvince.Latitude,
                lng = o.NewProvince.Longitude
            });
        }

        return res.Take(Math.Clamp(limit, 1, 30)).ToList();
    }

    public async Task<DistanceResult> DistanceAsync(string fromCode, string toCode)
    {
        var from = await db.Provinces.FirstOrDefaultAsync(p => p.Code == fromCode);
        var to = await db.Provinces.FirstOrDefaultAsync(p => p.Code == toCode);
        if (from == null || to == null)
            return new(false, "Không tìm thấy mã tỉnh xuất phát hoặc đích.", fromCode, null, 0, 0, toCode, null, 0, 0, 0, "", 0);
        if (from.Latitude == null || from.Longitude == null || to.Latitude == null || to.Longitude == null)
            return new(false, "Thiếu tọa độ trung tâm tỉnh.", from.Code, from.Name, 0, 0, to.Code, to.Name, 0, 0, 0, "", 0);

        double lat1 = from.Latitude.Value, lon1 = from.Longitude.Value;
        double lat2 = to.Latitude.Value, lon2 = to.Longitude.Value;

        const double R = 6371.0;
        double dLat = (lat2 - lat1) * Math.PI / 180.0;
        double dLon = (lon2 - lon1) * Math.PI / 180.0;
        double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
                 + Math.Cos(lat1 * Math.PI / 180.0) * Math.Cos(lat2 * Math.PI / 180.0)
                 * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        double km = Math.Round(R * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a)), 1);

        // Tính phương vị (Bearing)
        double y = Math.Sin(dLon) * Math.Cos(lat2 * Math.PI / 180.0);
        double x = Math.Cos(lat1 * Math.PI / 180.0) * Math.Sin(lat2 * Math.PI / 180.0)
                 - Math.Sin(lat1 * Math.PI / 180.0) * Math.Cos(lat2 * Math.PI / 180.0) * Math.Cos(dLon);
        double deg = (Math.Atan2(y, x) * 180.0 / Math.PI + 360.0) % 360.0;
        string[] dirs = { "Bắc", "Đông Bắc", "Đông", "Đông Nam", "Nam", "Tây Nam", "Tây", "Tây Bắc" };
        string bearing = km < 0.1 ? "Tại chỗ" : dirs[(int)Math.Round(deg / 45.0) % 8];
        double estHours = Math.Round((km * 1.18) / 62.0, 1);

        return new(true, null, from.Code, from.Name, lat1, lon1, to.Code, to.Name, lat2, lon2, km, bearing, estHours);
    }

    public async Task<object?> BoundaryAsync(string code)
    {
        var p = await db.Provinces.Include(x => x.Wards).FirstOrDefaultAsync(x => x.Code == code);
        if (p == null) return null;
        object? geojson = null;
        if (!string.IsNullOrWhiteSpace(p.BoundaryGeoJson))
            geojson = JsonSerializer.Deserialize<JsonElement>(p.BoundaryGeoJson);
        return new
        {
            p.Code,
            p.Name,
            p.Kind,
            p.Region,
            p.AdminCenter,
            p.AreaKm2,
            p.Population,
            centroid = new { lat = p.Latitude, lng = p.Longitude },
            wardsCount = p.Wards.Count,
            geojson
        };
    }

    public async Task<AddressLookupResult> LookupAddressAsync(string rawAddress)
    {
        var input = (rawAddress ?? "").Trim();
        if (string.IsNullOrWhiteSpace(input))
            return new(false, "", null, "Việt Nam", null, null, null, null, null, "Cần nhập chuỗi địa chỉ cần chuẩn hóa.", null, null);

        var parts = input.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var provinces = await db.Provinces.ToListAsync();
        var oldUnits = await db.OldProvinces.Include(x => x.NewProvince).ToListAsync();
        var wards = await db.Wards.Include(x => x.Province).ToListAsync();

        Province? matchedProvince = null;
        string? note = null;

        // Ưu tiên khớp từ phần cuối (Tỉnh/TP) hoặc toàn chuỗi
        for (int i = parts.Length - 1; i >= 0 && matchedProvince == null; i--)
        {
            var token = parts[i].Replace("Tỉnh ", "", StringComparison.OrdinalIgnoreCase)
                .Replace("Thành phố ", "", StringComparison.OrdinalIgnoreCase)
                .Replace("TP.", "", StringComparison.OrdinalIgnoreCase)
                .Replace("TP ", "", StringComparison.OrdinalIgnoreCase).Trim();
            matchedProvince = provinces.FirstOrDefault(p =>
                string.Equals(p.Name, parts[i], StringComparison.OrdinalIgnoreCase) ||
                p.Name.Contains(token, StringComparison.OrdinalIgnoreCase));
            if (matchedProvince == null)
            {
                var oldHit = oldUnits.FirstOrDefault(o =>
                    string.Equals(o.OldName, token, StringComparison.OrdinalIgnoreCase) ||
                    o.OldName.Contains(token, StringComparison.OrdinalIgnoreCase));
                if (oldHit?.NewProvince != null)
                {
                    matchedProvince = oldHit.NewProvince;
                    note = $"Chuyển đổi từ đơn vị cũ \"{oldHit.OldName}\" → \"{matchedProvince.Name}\" (sáp nhập 2025).";
                }
            }
        }

        if (matchedProvince == null)
        {
            var oldFallback = oldUnits.FirstOrDefault(o => input.Contains(o.OldName, StringComparison.OrdinalIgnoreCase));
            if (oldFallback?.NewProvince != null)
            {
                matchedProvince = oldFallback.NewProvince;
                note = $"Ánh xạ đơn vị cũ \"{oldFallback.OldName}\" → \"{matchedProvince.Name}\".";
            }
        }

        Ward? matchedWard = null;
        if (matchedProvince != null)
            matchedWard = wards.FirstOrDefault(w => w.ProvinceId == matchedProvince.Id && input.Contains(w.Name.Replace("Phường ", "").Replace("Xã ", ""), StringComparison.OrdinalIgnoreCase));
        else
            matchedWard = wards.FirstOrDefault(w => input.Contains(w.Name.Replace("Phường ", "").Replace("Xã ", ""), StringComparison.OrdinalIgnoreCase));

        if (matchedProvince == null && matchedWard?.Province != null)
            matchedProvince = matchedWard.Province;

        if (matchedProvince == null)
            return new(false, input, null, "Việt Nam", null, null, null, null, null, "Không nhận diện được Tỉnh/TP trong địa chỉ.", null, null);

        var canonical = matchedWard != null
            ? $"{matchedWard.Name}, {matchedProvince.Name}, Việt Nam"
            : $"{matchedProvince.Name}, Việt Nam";

        return new(
            true,
            input,
            canonical,
            "Việt Nam",
            matchedProvince.Region,
            matchedProvince.Code,
            matchedProvince.Name,
            matchedWard?.Name,
            matchedWard?.OldDistrict,
            note ?? "Chuẩn hóa theo danh mục hành chính 2 cấp VN 2025.",
            matchedWard?.Latitude ?? matchedProvince.Latitude,
            matchedWard?.Longitude ?? matchedProvince.Longitude
        );
    }
}
