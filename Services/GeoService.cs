using Microsoft.EntityFrameworkCore;
using MiniGeo.Data;
using MiniGeo.Models;

namespace MiniGeo.Services;

public record SearchHit(string Type, string Name, string Detail, string? Code);
public record ConvertResult(bool ok, string msg, string? oldName, string? newProvince, string? kind, string? region);
public record GeoDash(int Provinces, int Cities, int Wards, int OldMapped, List<Province> ByRegionSample);

public interface IGeoService
{
    Task<List<Province>> ProvincesAsync(string? region);
    Task<Province?> GetProvinceAsync(string code);
    Task<List<SearchHit>> SearchAsync(string q);
    Task<ConvertResult> ConvertAsync(string oldProvince);
    Task<GeoDash> DashboardAsync();
}

public class GeoService(AppDbContext db) : IGeoService
{
    public Task<List<Province>> ProvincesAsync(string? region)
    {
        var q = db.Provinces.AsQueryable();
        if (!string.IsNullOrWhiteSpace(region)) q = q.Where(p => p.Region == region);
        return q.OrderBy(p => p.Kind == "Tỉnh").ThenBy(p => p.Name).ToListAsync();
    }

    public Task<Province?> GetProvinceAsync(string code) =>
        db.Provinces.Include(p => p.Wards).Include(p => p.OldUnits).FirstOrDefaultAsync(p => p.Code == code);

    public async Task<List<SearchHit>> SearchAsync(string q)
    {
        q = (q ?? "").Trim();
        if (q.Length < 1) return new();
        var hits = new List<SearchHit>();
        foreach (var p in await db.Provinces.Where(p => p.Name.Contains(q)).Take(10).ToListAsync())
            hits.Add(new SearchHit("Tỉnh/TP", p.Name, $"{p.Kind} · vùng {p.Region}", p.Code));
        foreach (var w in await db.Wards.Include(x => x.Province).Where(w => w.Name.Contains(q)).Take(10).ToListAsync())
            hits.Add(new SearchHit("Phường/Xã", w.Name, $"{w.Kind} · {w.Province?.Name}", w.Code));
        foreach (var o in await db.OldProvinces.Include(x => x.NewProvince).Where(o => o.OldName.Contains(q)).Take(10).ToListAsync())
            if (!string.Equals(o.OldName, o.NewProvince?.Name, StringComparison.OrdinalIgnoreCase))
                hits.Add(new SearchHit("Tỉnh cũ", o.OldName, $"→ nay thuộc {o.NewProvince?.Name}", o.NewProvince?.Code));
        return hits;
    }

    // Chuyển đổi tên tỉnh CŨ → đơn vị MỚI sau sáp nhập.
    public async Task<ConvertResult> ConvertAsync(string oldProvince)
    {
        oldProvince = (oldProvince ?? "").Trim();
        if (oldProvince.Length < 1) return new(false, "Nhập tên tỉnh/thành cũ.", null, null, null, null);
        var norm = oldProvince.Replace("Tỉnh ", "").Replace("Thành phố ", "").Replace("TP.", "").Replace("TP ", "").Trim();
        var o = await db.OldProvinces.Include(x => x.NewProvince)
            .FirstOrDefaultAsync(x => x.OldName == norm || x.OldName.Contains(norm) || norm.Contains(x.OldName));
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
}
