using Microsoft.EntityFrameworkCore;
using MiniGeo.Models;
namespace MiniGeo.Data;

public static class Seeder
{
    // 34 đơn vị hành chính cấp tỉnh sau sáp nhập 2025 (6 TP TW + 28 tỉnh).
    // (code, tên, loại, vùng, các tỉnh cũ nhập vào — trống = giữ nguyên)
    private static readonly (string code, string name, string kind, string region, string? merged)[] P =
    {
        ("01","Hà Nội","Thành phố Trung ương","Bắc",null),
        ("31","Hải Phòng","Thành phố Trung ương","Bắc","Hải Phòng, Hải Dương"),
        ("46","Huế","Thành phố Trung ương","Trung",null),
        ("48","Đà Nẵng","Thành phố Trung ương","Trung","Đà Nẵng, Quảng Nam"),
        ("79","TP. Hồ Chí Minh","Thành phố Trung ương","Nam","TP.HCM, Bình Dương, Bà Rịa - Vũng Tàu"),
        ("92","Cần Thơ","Thành phố Trung ương","Nam","Cần Thơ, Sóc Trăng, Hậu Giang"),
        ("04","Cao Bằng","Tỉnh","Bắc",null),
        ("08","Tuyên Quang","Tỉnh","Bắc","Tuyên Quang, Hà Giang"),
        ("10","Lào Cai","Tỉnh","Bắc","Lào Cai, Yên Bái"),
        ("11","Điện Biên","Tỉnh","Bắc",null),
        ("12","Lai Châu","Tỉnh","Bắc",null),
        ("14","Sơn La","Tỉnh","Bắc",null),
        ("19","Thái Nguyên","Tỉnh","Bắc","Thái Nguyên, Bắc Kạn"),
        ("20","Lạng Sơn","Tỉnh","Bắc",null),
        ("22","Quảng Ninh","Tỉnh","Bắc",null),
        ("25","Phú Thọ","Tỉnh","Bắc","Phú Thọ, Vĩnh Phúc, Hòa Bình"),
        ("27","Bắc Ninh","Tỉnh","Bắc","Bắc Ninh, Bắc Giang"),
        ("33","Hưng Yên","Tỉnh","Bắc","Hưng Yên, Thái Bình"),
        ("37","Ninh Bình","Tỉnh","Bắc","Ninh Bình, Hà Nam, Nam Định"),
        ("38","Thanh Hóa","Tỉnh","Trung",null),
        ("40","Nghệ An","Tỉnh","Trung",null),
        ("42","Hà Tĩnh","Tỉnh","Trung",null),
        ("45","Quảng Trị","Tỉnh","Trung","Quảng Trị, Quảng Bình"),
        ("51","Quảng Ngãi","Tỉnh","Trung","Quảng Ngãi, Kon Tum"),
        ("52","Gia Lai","Tỉnh","Trung","Gia Lai, Bình Định"),
        ("56","Khánh Hòa","Tỉnh","Trung","Khánh Hòa, Ninh Thuận"),
        ("66","Đắk Lắk","Tỉnh","Trung","Đắk Lắk, Phú Yên"),
        ("68","Lâm Đồng","Tỉnh","Trung","Lâm Đồng, Đắk Nông, Bình Thuận"),
        ("70","Đồng Nai","Tỉnh","Nam","Đồng Nai, Bình Phước"),
        ("72","Tây Ninh","Tỉnh","Nam","Tây Ninh, Long An"),
        ("82","Đồng Tháp","Tỉnh","Nam","Đồng Tháp, Tiền Giang"),
        ("86","Vĩnh Long","Tỉnh","Nam","Vĩnh Long, Bến Tre, Trà Vinh"),
        ("89","An Giang","Tỉnh","Nam","An Giang, Kiên Giang"),
        ("96","Cà Mau","Tỉnh","Nam","Cà Mau, Bạc Liêu"),
    };

    // vài phường/xã mẫu (tỉnh code, tên phường, loại, các đơn vị cũ nhập)
    private static readonly (string pcode, string name, string kind, string? merged)[] W =
    {
        ("01","Phường Hoàn Kiếm","Phường","Hoàn Kiếm (một phần), Hàng Bạc, Hàng Đào"),
        ("01","Phường Ba Đình","Phường","Ba Đình, Điện Biên, Quán Thánh"),
        ("01","Phường Cầu Giấy","Phường","Dịch Vọng, Quan Hoa"),
        ("79","Phường Sài Gòn","Phường","Bến Nghé, Bến Thành, Đa Kao (Quận 1)"),
        ("79","Phường Chợ Lớn","Phường","Phường 11, 12, 13 (Quận 5)"),
        ("79","Phường Thủ Đức","Phường","Linh Chiểu, Trường Thọ (TP Thủ Đức)"),
        ("48","Phường Hải Châu","Phường","Hải Châu 1, Hải Châu 2, Nam Dương"),
        ("48","Phường Hội An","Phường","Minh An, Cẩm Phô (TP Hội An cũ)"),
    };

    public static async Task SeedAsync(AppDbContext db)
    {
        await db.Database.EnsureCreatedAsync();
        if (await db.Provinces.AnyAsync()) return;

        var provinces = P.Select(x => new Province { Code = x.code, Name = x.name, Kind = x.kind, Region = x.region, MergedFrom = x.merged }).ToList();
        db.Provinces.AddRange(provinces);
        await db.SaveChangesAsync();

        var byCode = provinces.ToDictionary(p => p.Code);

        // Bản đồ tỉnh cũ → mới: mỗi tên trong MergedFrom (hoặc chính nó nếu giữ nguyên) map tới tỉnh mới.
        var olds = new List<OldProvince>();
        foreach (var p in provinces)
        {
            var names = string.IsNullOrWhiteSpace(p.MergedFrom)
                ? new[] { p.Name.Replace("TP. ", "").Replace("Thành phố ", "") }
                : p.MergedFrom.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            foreach (var nm in names)
                olds.Add(new OldProvince { OldName = nm, OldCode = "", NewProvinceId = p.Id });
        }
        db.OldProvinces.AddRange(olds);

        int wc = 1;
        foreach (var w in W)
            if (byCode.TryGetValue(w.pcode, out var pv))
                db.Wards.Add(new Ward { Code = pv.Code + wc++.ToString("D3"), Name = w.name, Kind = w.kind, ProvinceId = pv.Id, MergedFrom = w.merged });

        await db.SaveChangesAsync();
        await MigratePostgresAsync(db);
    }

    private static async Task MigratePostgresAsync(AppDbContext db)
    {
        if (!db.Database.IsNpgsql()) return;
        try { await db.Database.ExecuteSqlRawAsync("SELECT 1"); } catch { }
    }
}
