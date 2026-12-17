using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MiniGeo.Data;
using MiniGeo.Models;

namespace MiniGeo.Services;

public record SearchHit(string Type, string Name, string Detail, string? Code);
public record ConvertResult(bool ok, string msg, string? oldName, string? newProvince, string? kind, string? region,
    string? oldCode = null, string? newCode = null, string? adminCenter = null, string? taxAuthorityCode = null,
    string? defaultZoneCode = null, string? mergedFrom = null);
public record GeoDash(int Provinces, int Cities, int Wards, int OldMapped, List<Province> ByRegionSample);
public record DistanceResult(bool Ok, string? Error, string? FromCode, string? FromName, double FromLat, double FromLng, string? ToCode, string? ToName, double ToLat, double ToLng, double DistanceKm, string Bearing, double EstimatedHours);
public record AddressLookupResult(bool Ok, string Input, string? CanonicalAddress, string? Country, string? Region, string? ProvinceCode, string? ProvinceName, string? WardName, string? OldDistrict, string? Note, double? Latitude, double? Longitude,
    double ConfidenceScore = 0.0, string? TaxAuthorityCode = null, string? DefaultZoneCode = null);

public record WardDirectoryDto(string Code, string Name, string Kind, string ProvinceCode, string ProvinceName, string Region, string? OldDistrict, string? MergedFrom, double? Latitude, double? Longitude, bool IsRemoteOda, string? GeographyTier);
public record PagedResult<T>(List<T> Items, int Total, int Page, int PageSize, int TotalPages);
public record BatchLookupItem(string Input, bool Ok, double ConfidenceScore, string? CanonicalAddress, string? ProvinceCode, string? ProvinceName, string? TaxAuthorityCode, string? DefaultZoneCode, string? WardName, string? OldDistrict, string? Note);
public record BatchLookupResponse(int Total, int MatchedCount, double AvgConfidence, List<BatchLookupItem> Results);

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
    Task<PagedResult<WardDirectoryDto>> WardsAsync(string? provinceCode, string? kind, string? q, int page = 1, int pageSize = 15);
    Task<List<object>> ResolveOldToNewListAsync(string? q);
    Task<object?> ResolveNewToOldAsync(string provinceCode);
    Task<BatchLookupResponse> LookupBatchAsync(IEnumerable<string> addresses);
}

public class GeoService(AppDbContext db) : IGeoService
{
    public static string FoldVietnamese(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return "";
        var normalized = input.Trim().Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normalized.Length);
        foreach (var ch in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                sb.Append(char.ToLowerInvariant(ch));
        }
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    private static string StripPrefix(string? input) =>
        (input ?? "")
            .Replace("Tỉnh ", "", StringComparison.OrdinalIgnoreCase)
            .Replace("Thành phố ", "", StringComparison.OrdinalIgnoreCase)
            .Replace("TP.", "", StringComparison.OrdinalIgnoreCase)
            .Replace("TP ", "", StringComparison.OrdinalIgnoreCase)
            .Trim();

    public Task<List<Province>> ProvincesAsync(string? region)
    {
        var q = db.Provinces.AsNoTracking().Include(p => p.Wards).AsQueryable();
        if (!string.IsNullOrWhiteSpace(region)) q = q.Where(p => p.Region == region);
        return q.OrderBy(p => p.Kind == "Tỉnh").ThenBy(p => p.Name).ToListAsync();
    }

    public Task<Province?> GetProvinceAsync(string code) =>
        db.Provinces.Include(p => p.Wards).Include(p => p.OldUnits).FirstOrDefaultAsync(p => p.Code == code);

    public async Task<PagedResult<WardDirectoryDto>> WardsAsync(string? provinceCode, string? kind, string? q, int page = 1, int pageSize = 15)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 200);

        var query = db.Wards.AsNoTracking().Include(w => w.Province).AsQueryable();
        if (!string.IsNullOrWhiteSpace(provinceCode))
            query = query.Where(w => w.Province != null && w.Province.Code == provinceCode.Trim());
        if (!string.IsNullOrWhiteSpace(kind))
            query = query.Where(w => w.Kind == kind.Trim());

        var rows = await query.AsNoTracking().OrderBy(w => w.Province!.Code).ThenBy(w => w.Name).ToListAsync();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var fq = FoldVietnamese(q);
            rows = rows.Where(w =>
                FoldVietnamese(w.Code).Contains(fq) ||
                FoldVietnamese(w.Name).Contains(fq) ||
                FoldVietnamese(w.OldDistrict).Contains(fq) ||
                FoldVietnamese(w.MergedFrom).Contains(fq) ||
                FoldVietnamese(w.Province?.Name).Contains(fq) ||
                FoldVietnamese(w.GeographyTier).Contains(fq)).ToList();
        }

        var total = rows.Count;
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        page = Math.Min(page, totalPages);
        var items = rows.Skip((page - 1) * pageSize).Take(pageSize)
            .Select(w => new WardDirectoryDto(
                w.Code, w.Name, w.Kind,
                w.Province?.Code ?? "", w.Province?.Name ?? "", w.Province?.Region ?? "",
                w.OldDistrict, w.MergedFrom, w.Latitude, w.Longitude, w.IsRemoteOda, w.GeographyTier))
            .ToList();

        return new PagedResult<WardDirectoryDto>(items, total, page, pageSize, totalPages);
    }

    public async Task<List<SearchHit>> SearchAsync(string q)
    {
        q = (q ?? "").Trim();
        if (q.Length < 1) return new();
        var pat = $"%{q}%";
        var hits = new List<SearchHit>();
        foreach (var p in await db.Provinces.AsNoTracking().Where(p => EF.Functions.Like(p.Name, pat) || EF.Functions.Like(p.Code, pat)).Take(12).ToListAsync())
            hits.Add(new SearchHit("Tỉnh/TP", p.Name, $"{p.Kind} · Vùng {p.Region}", p.Code));
        foreach (var w in await db.Wards.AsNoTracking().Include(x => x.Province).Where(w => EF.Functions.Like(w.Name, pat) || (w.OldDistrict != null && EF.Functions.Like(w.OldDistrict, pat))).Take(12).ToListAsync())
            hits.Add(new SearchHit("Phường/Xã", w.Name, $"{w.Kind} · {w.Province?.Name}" + (w.OldDistrict != null ? $" (trước: {w.OldDistrict})" : ""), w.Province?.Code));
        foreach (var o in await db.OldProvinces.AsNoTracking().Include(x => x.NewProvince).Where(o => EF.Functions.Like(o.OldName, pat) || EF.Functions.Like(o.OldCode, pat)).Take(12).ToListAsync())
            if (!string.Equals(o.OldName, o.NewProvince?.Name, StringComparison.OrdinalIgnoreCase))
                hits.Add(new SearchHit("Tỉnh cũ", $"{o.OldName} ({o.OldCode})", $"→ nay thuộc {o.NewProvince?.Name}", o.NewProvince?.Code));
        return hits;
    }

    // Chuyển đổi tên/mã tỉnh CŨ → đơn vị MỚI sau sáp nhập 2025.
    public async Task<ConvertResult> ConvertAsync(string oldProvince)
    {
        oldProvince = (oldProvince ?? "").Trim();
        if (oldProvince.Length < 1) return new(false, "Nhập tên hoặc mã tỉnh/thành cũ.", null, null, null, null);
        var norm = StripPrefix(oldProvince);
        var fold = FoldVietnamese(norm);

        var allOlds = await db.OldProvinces.AsNoTracking().Include(x => x.NewProvince).ToListAsync();
        var o = allOlds.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x.OldCode) && string.Equals(x.OldCode, norm, StringComparison.OrdinalIgnoreCase))
             ?? allOlds.FirstOrDefault(x => string.Equals(x.OldName, norm, StringComparison.OrdinalIgnoreCase))
             ?? allOlds.FirstOrDefault(x => FoldVietnamese(x.OldName) == fold)
             ?? allOlds.FirstOrDefault(x => FoldVietnamese(x.OldName).Contains(fold, StringComparison.Ordinal))
             ?? allOlds.FirstOrDefault(x => fold.Contains(FoldVietnamese(x.OldName), StringComparison.Ordinal));

        if (o?.NewProvince == null) return new(false, $"Không tìm thấy tỉnh cũ \"{oldProvince}\".", oldProvince, null, null, null);
        var np = o.NewProvince;
        var msg = string.Equals(o.OldName, np.Name, StringComparison.OrdinalIgnoreCase) || string.Equals(o.OldName, "TP.HCM", StringComparison.OrdinalIgnoreCase) && np.Code == "79"
            ? "Đơn vị giữ nguyên hoặc mở rộng trung tâm sau sáp nhập 2025."
            : $"Đã sáp nhập vào {np.Name} (Mã {np.Code}).";
        return new(true, msg, o.OldName, np.Name, np.Kind, np.Region, o.OldCode, np.Code, np.AdminCenter, np.TaxAuthorityCode, np.DefaultZoneCode, np.MergedFrom);
    }

    public async Task<List<object>> ResolveOldToNewListAsync(string? q)
    {
        var fq = FoldVietnamese(StripPrefix(q));
        var olds = await db.OldProvinces.AsNoTrackingWithIdentityResolution()
            .Include(o => o.NewProvince)!.ThenInclude(p => p!.Wards)
            .Include(o => o.NewProvince)!.ThenInclude(p => p!.OldUnits)
            .OrderBy(o => o.OldCode).ThenBy(o => o.OldName)
            .ToListAsync();

        if (!string.IsNullOrWhiteSpace(fq))
        {
            olds = olds.Where(o =>
                FoldVietnamese(o.OldCode).Contains(fq) ||
                FoldVietnamese(o.OldName).Contains(fq) ||
                FoldVietnamese(o.NewProvince?.Name).Contains(fq) ||
                FoldVietnamese(o.NewProvince?.Code).Contains(fq)).ToList();
        }

        return olds.Select(o => new
        {
            o.Id,
            o.OldCode,
            o.OldName,
            newCode = o.NewProvince?.Code ?? "",
            newProvince = o.NewProvince?.Name ?? "",
            kind = o.NewProvince?.Kind ?? "",
            region = o.NewProvince?.Region ?? "",
            adminCenter = o.NewProvince?.AdminCenter,
            taxAuthorityCode = o.NewProvince?.TaxAuthorityCode,
            defaultZoneCode = o.NewProvince?.DefaultZoneCode,
            mergedFrom = o.NewProvince?.MergedFrom,
            isMerged = o.NewProvince != null && o.NewProvince.OldUnits.Count > 1,
            wardsCount = o.NewProvince?.Wards.Count ?? 0,
            siblings = o.NewProvince?.OldUnits.Select(u => new { u.OldCode, u.OldName }).OrderBy(u => u.OldCode).ToList(),
            wards = o.NewProvince?.Wards.OrderBy(w => w.Name).Take(12).Select(w => new { w.Code, w.Name, w.Kind, w.OldDistrict }).ToList()
        }).Cast<object>().ToList();
    }

    public async Task<object?> ResolveNewToOldAsync(string provinceCode)
    {
        var p = await db.Provinces.AsNoTracking()
            .Include(x => x.Wards)
            .Include(x => x.OldUnits)
            .FirstOrDefaultAsync(x => x.Code == provinceCode.Trim());
        if (p == null) return null;

        return new
        {
            p.Code,
            p.Name,
            p.Kind,
            p.Region,
            p.AdminCenter,
            p.TaxAuthorityCode,
            p.DefaultZoneCode,
            p.AreaKm2,
            p.Population,
            p.MergedFrom,
            predecessors = p.OldUnits.OrderBy(o => o.OldCode).ThenBy(o => o.OldName)
                .Select(o => new { o.OldCode, o.OldName, isSameName = string.Equals(o.OldName, p.Name, StringComparison.OrdinalIgnoreCase) }),
            wards = p.Wards.OrderBy(w => w.Name)
                .Select(w => new { w.Code, w.Name, w.Kind, w.OldDistrict, w.MergedFrom, w.IsRemoteOda, w.GeographyTier })
        };
    }

    public async Task<GeoDash> DashboardAsync()
    {
        var all = await db.Provinces.AsNoTracking().ToListAsync();
        return new GeoDash(
            all.Count,
            all.Count(p => p.Kind.Contains("Thành phố")),
            await db.Wards.CountAsync(),
            await db.OldProvinces.CountAsync(),
            all.OrderBy(p => p.Region).ThenBy(p => p.Name).ToList());
    }

    public async Task<object> HierarchyAsync()
    {
        var provinces = await db.Provinces.AsNoTracking().Include(p => p.Wards).Include(p => p.OldUnits)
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
                p.Region,
                p.AdminCenter,
                p.TaxAuthorityCode,
                p.DefaultZoneCode,
                p.Latitude,
                p.Longitude,
                p.AreaKm2,
                p.Population,
                p.MergedFrom,
                wardsCount = p.Wards.Count,
                oldUnits = p.OldUnits.OrderBy(o => o.OldCode).Select(o => string.IsNullOrWhiteSpace(o.OldCode) ? o.OldName : $"{o.OldName} ({o.OldCode})").ToList(),
                wards = p.Wards.OrderBy(w => w.Name).Select(w => new
                {
                    w.Code, w.Name, w.Kind, w.OldDistrict, w.MergedFrom, w.Latitude, w.Longitude, w.IsRemoteOda, w.GeographyTier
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
        var fq = FoldVietnamese(q);
        var res = new List<object>();

        var provs = await db.Provinces.AsNoTracking().OrderBy(p => p.Name).ToListAsync();
        foreach (var p in provs.Where(p => FoldVietnamese(p.Name).Contains(fq) || FoldVietnamese(p.Code).Contains(fq)).Take(limit))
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

        var wards = await db.Wards.AsNoTracking().Include(w => w.Province).OrderBy(w => w.Name).ToListAsync();
        foreach (var w in wards.Where(w => FoldVietnamese(w.Name).Contains(fq) || FoldVietnamese(w.OldDistrict).Contains(fq)).Take(limit))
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

        var olds = await db.OldProvinces.AsNoTracking().Include(o => o.NewProvince).ToListAsync();
        foreach (var o in olds.Where(o => FoldVietnamese(o.OldName).Contains(fq) || FoldVietnamese(o.OldCode).Contains(fq)).Take(limit))
        {
            if (o.NewProvince == null) continue;
            if (string.Equals(o.OldName, o.NewProvince.Name, StringComparison.OrdinalIgnoreCase)) continue;
            res.Add(new
            {
                level = "OldProvince",
                code = o.NewProvince.Code,
                label = $"{o.OldName} ({o.OldCode} cũ)",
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
            p.TaxAuthorityCode,
            p.DefaultZoneCode,
            p.AreaKm2,
            p.Population,
            centroid = new { lat = p.Latitude, lng = p.Longitude },
            wardsCount = p.Wards.Count,
            geojson
        };
    }

    public async Task<AddressLookupResult> LookupAddressAsync(string rawAddress)
    {
        var provinces = await db.Provinces.AsNoTracking().ToListAsync();
        var oldUnits = await db.OldProvinces.AsNoTracking().Include(x => x.NewProvince).ToListAsync();
        var wards = await db.Wards.AsNoTracking().Include(x => x.Province).ToListAsync();
        return LookupAddressCore(rawAddress, provinces, oldUnits, wards);
    }

    public async Task<BatchLookupResponse> LookupBatchAsync(IEnumerable<string> addresses)
    {
        var list = (addresses ?? Array.Empty<string>())
            .Select(a => (a ?? "").Trim())
            .Where(a => a.Length > 0)
            .Take(500)
            .ToList();

        var provinces = await db.Provinces.AsNoTracking().ToListAsync();
        var oldUnits = await db.OldProvinces.AsNoTracking().Include(x => x.NewProvince).ToListAsync();
        var wards = await db.Wards.AsNoTracking().Include(x => x.Province).ToListAsync();

        var results = list.Select(addr =>
        {
            var r = LookupAddressCore(addr, provinces, oldUnits, wards);
            return new BatchLookupItem(
                addr, r.Ok, r.ConfidenceScore, r.CanonicalAddress,
                r.ProvinceCode, r.ProvinceName, r.TaxAuthorityCode, r.DefaultZoneCode,
                r.WardName, r.OldDistrict, r.Note);
        }).ToList();

        var matched = results.Count(r => r.Ok);
        var avgConf = results.Count > 0 ? Math.Round(results.Average(r => r.ConfidenceScore), 2) : 0.0;
        return new BatchLookupResponse(results.Count, matched, avgConf, results);
    }

    private static AddressLookupResult LookupAddressCore(string rawAddress, List<Province> provinces, List<OldProvince> oldUnits, List<Ward> wards)
    {
        var input = (rawAddress ?? "").Trim();
        if (string.IsNullOrWhiteSpace(input))
            return new(false, "", null, "Việt Nam", null, null, null, null, null, "Cần nhập chuỗi địa chỉ cần chuẩn hóa.", null, null, 0.0);

        var parts = input.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var foldInput = FoldVietnamese(input);

        Province? matchedProvince = null;
        string? note = null;
        double confidence = 0.0;
        bool viaOldProvince = false;

        for (int i = parts.Length - 1; i >= 0 && matchedProvince == null; i--)
        {
            var token = StripPrefix(parts[i]);
            var foldToken = FoldVietnamese(token);
            var foldPart = FoldVietnamese(parts[i]);

            matchedProvince = provinces.FirstOrDefault(p =>
                FoldVietnamese(p.Name) == foldPart ||
                FoldVietnamese(StripPrefix(p.Name)) == foldToken ||
                FoldVietnamese(p.Name).Contains(foldToken, StringComparison.Ordinal));

            if (matchedProvince != null)
            {
                confidence = FoldVietnamese(StripPrefix(matchedProvince.Name)) == foldToken ? 0.88 : 0.80;
                break;
            }

            var oldHit = oldUnits.FirstOrDefault(o =>
                FoldVietnamese(o.OldName) == foldToken ||
                (!string.IsNullOrWhiteSpace(o.OldCode) && string.Equals(o.OldCode, token, StringComparison.OrdinalIgnoreCase)) ||
                FoldVietnamese(o.OldName).Contains(foldToken, StringComparison.Ordinal));
            if (oldHit?.NewProvince != null)
            {
                matchedProvince = oldHit.NewProvince;
                viaOldProvince = true;
                confidence = FoldVietnamese(oldHit.OldName) == foldToken ? 0.84 : 0.76;
                note = $"Chuyển đổi từ đơn vị cũ \"{oldHit.OldName}\" ({oldHit.OldCode}) → \"{matchedProvince.Name}\" (sáp nhập 2025).";
            }
        }

        if (matchedProvince == null)
        {
            var oldFallback = oldUnits.FirstOrDefault(o => foldInput.Contains(FoldVietnamese(o.OldName), StringComparison.Ordinal));
            if (oldFallback?.NewProvince != null)
            {
                matchedProvince = oldFallback.NewProvince;
                viaOldProvince = true;
                confidence = 0.72;
                note = $"Ánh xạ đơn vị cũ \"{oldFallback.OldName}\" ({oldFallback.OldCode}) → \"{matchedProvince.Name}\".";
            }
        }

        Ward? matchedWard = null;
        string StripWardType(string name) =>
            FoldVietnamese(name
                .Replace("Phường ", "", StringComparison.OrdinalIgnoreCase)
                .Replace("Xã ", "", StringComparison.OrdinalIgnoreCase)
                .Replace("Đặc khu ", "", StringComparison.OrdinalIgnoreCase)
                .Trim());

        if (matchedProvince != null)
            matchedWard = wards.FirstOrDefault(w => w.ProvinceId == matchedProvince.Id && foldInput.Contains(StripWardType(w.Name), StringComparison.Ordinal));
        else
            matchedWard = wards.FirstOrDefault(w => foldInput.Contains(StripWardType(w.Name), StringComparison.Ordinal));

        if (matchedProvince == null && matchedWard?.Province != null)
        {
            matchedProvince = matchedWard.Province;
            confidence = 0.78;
        }
        else if (matchedWard != null && matchedProvince != null)
        {
            confidence = viaOldProvince ? 0.92 : 0.98;
        }

        if (matchedProvince == null)
            return new(false, input, null, "Việt Nam", null, null, null, null, null, "Không nhận diện được Tỉnh/TP trong địa chỉ.", null, null, 0.15);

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
            matchedWard?.Longitude ?? matchedProvince.Longitude,
            Math.Round(confidence, 2),
            matchedProvince.TaxAuthorityCode,
            matchedProvince.DefaultZoneCode
        );
    }
}
