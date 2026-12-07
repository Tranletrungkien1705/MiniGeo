using System.Globalization;
using Microsoft.EntityFrameworkCore;
using MiniGeo.Models;

namespace MiniGeo.Data;

public static class Seeder
{
    // 34 đơn vị hành chính cấp tỉnh sau sáp nhập 2025 (6 TP TW + 28 tỉnh) kèm tọa độ trung tâm, diện tích, dân số.
    private static readonly (string code, string name, string kind, string region, string? merged, double lat, double lng, double areaKm2, long pop, string center)[] P =
    {
        ("01","Hà Nội","Thành phố Trung ương","Bắc",null,21.0285,105.8542,3359.8,8500000,"Hoàn Kiếm"),
        ("31","Hải Phòng","Thành phố Trung ương","Bắc","Hải Phòng, Hải Dương",20.8449,106.6881,3194.7,4100000,"Hồng Bàng"),
        ("46","Huế","Thành phố Trung ương","Trung",null,16.4637,107.5909,4947.1,1230000,"Thuận Hóa"),
        ("48","Đà Nẵng","Thành phố Trung ương","Trung","Đà Nẵng, Quảng Nam",16.0544,108.2022,11859.6,2750000,"Hải Châu"),
        ("79","TP. Hồ Chí Minh","Thành phố Trung ương","Nam","TP.HCM, Bình Dương, Bà Rịa - Vũng Tàu",10.7769,106.7009,6772.6,13600000,"Sài Gòn"),
        ("92","Cần Thơ","Thành phố Trung ương","Nam","Cần Thơ, Sóc Trăng, Hậu Giang",10.0452,105.7469,6360.8,3250000,"Ninh Kiều"),
        ("04","Cao Bằng","Tỉnh","Bắc",null,22.6663,106.2522,6700.4,550000,"Thục Phán"),
        ("08","Tuyên Quang","Tỉnh","Bắc","Tuyên Quang, Hà Giang",21.8236,105.2142,13795.5,1740000,"Minh Xuân"),
        ("10","Lào Cai","Tỉnh","Bắc","Lào Cai, Yên Bái",22.4809,103.9755,13257.0,1660000,"Lào Cai"),
        ("11","Điện Biên","Tỉnh","Bắc",null,21.3860,103.0230,9539.9,650000,"Điện Biên Phủ"),
        ("12","Lai Châu","Tỉnh","Bắc",null,22.3862,103.4703,9068.7,490000,"Tân Phong"),
        ("14","Sơn La","Tỉnh","Bắc",null,21.3256,103.9188,14109.8,1320000,"Chiềng Cơi"),
        ("19","Thái Nguyên","Tỉnh","Bắc","Thái Nguyên, Bắc Kạn",21.5942,105.8482,8375.3,1670000,"Phan Đình Phùng"),
        ("20","Lạng Sơn","Tỉnh","Bắc",null,21.8537,106.7615,8310.2,810000,"Lương Văn Tri"),
        ("22","Quảng Ninh","Tỉnh","Bắc",null,20.9599,107.0425,6207.9,1380000,"Hạ Long"),
        ("25","Phú Thọ","Tỉnh","Bắc","Phú Thọ, Vĩnh Phúc, Hòa Bình",21.3227,105.4020,9361.4,3660000,"Việt Trì"),
        ("27","Bắc Ninh","Tỉnh","Bắc","Bắc Ninh, Bắc Giang",21.1861,106.0763,4718.6,3500000,"Kinh Bắc"),
        ("33","Hưng Yên","Tỉnh","Bắc","Hưng Yên, Thái Bình",20.6464,106.0511,2514.8,3200000,"Phố Hiến"),
        ("37","Ninh Bình","Tỉnh","Bắc","Ninh Bình, Hà Nam, Nam Định",20.2506,105.9745,3942.6,3820000,"Hoa Lư"),
        ("38","Thanh Hóa","Tỉnh","Trung",null,19.8067,105.7852,11114.7,3740000,"Hạc Thành"),
        ("40","Nghệ An","Tỉnh","Trung",null,18.6796,105.6813,16486.5,3470000,"Thành Vinh"),
        ("42","Hà Tĩnh","Tỉnh","Trung",null,18.3428,105.9057,5994.4,1320000,"Thành Sen"),
        ("45","Quảng Trị","Tỉnh","Trung","Quảng Trị, Quảng Bình",16.8163,107.1003,12700.0,1580000,"Đông Hà"),
        ("51","Quảng Ngãi","Tỉnh","Trung","Quảng Ngãi, Kon Tum",15.1214,108.8044,14832.6,1860000,"Cẩm Thành"),
        ("52","Gia Lai","Tỉnh","Trung","Gia Lai, Bình Định",13.9833,108.0000,21576.5,3150000,"Quy Nhơn"),
        ("56","Khánh Hòa","Tỉnh","Trung","Khánh Hòa, Ninh Thuận",12.2388,109.1967,8555.9,1880000,"Nha Trang"),
        ("66","Đắk Lắk","Tỉnh","Trung","Đắk Lắk, Phú Yên",12.6662,108.0378,18096.4,2830000,"Buôn Ma Thuột"),
        ("68","Lâm Đồng","Tỉnh","Trung","Lâm Đồng, Đắk Nông, Bình Thuận",11.9404,108.4583,24233.1,3320000,"Xuân Hương - Đà Lạt"),
        ("70","Đồng Nai","Tỉnh","Nam","Đồng Nai, Bình Phước",10.9453,106.8243,12737.2,4420000,"Trấn Biên"),
        ("72","Tây Ninh","Tỉnh","Nam","Tây Ninh, Long An",11.3352,106.1099,8536.4,2950000,"Tân Ninh"),
        ("82","Đồng Tháp","Tỉnh","Nam","Đồng Tháp, Tiền Giang",10.4938,105.6882,5938.6,3390000,"Cao Lãnh"),
        ("86","Vĩnh Long","Tỉnh","Nam","Vĩnh Long, Bến Tre, Trà Vinh",10.2537,105.9722,6296.2,3360000,"Long Châu"),
        ("89","An Giang","Tỉnh","Nam","An Giang, Kiên Giang",10.5216,105.1259,9888.9,3680000,"Rạch Giá"),
        ("96","Cà Mau","Tỉnh","Nam","Cà Mau, Bạc Liêu",9.1768,105.1524,7942.4,2140000,"Tân Thành")
    };

    private static readonly (string pcode, string name, string kind, string? merged, string oldDist, double lat, double lng)[] W =
    {
        ("01","Phường Hoàn Kiếm","Phường","Hoàn Kiếm (một phần), Hàng Bạc, Hàng Đào","Quận Hoàn Kiếm",21.0288,105.8525),
        ("01","Phường Ba Đình","Phường","Ba Đình, Điện Biên, Quán Thánh","Quận Ba Đình",21.0352,105.8342),
        ("01","Phường Cầu Giấy","Phường","Dịch Vọng, Quan Hoa","Quận Cầu Giấy",21.0333,105.7944),
        ("01","Phường Hà Đông","Phường","Quang Trung, Yết Kiêu, Nguyễn Trãi","Quận Hà Đông",20.9718,105.7785),
        ("79","Phường Sài Gòn","Phường","Bến Nghé, Bến Thành, Đa Kao","Quận 1",10.7798,106.6990),
        ("79","Phường Chợ Lớn","Phường","Phường 11, 12, 13","Quận 5",10.7536,106.6625),
        ("79","Phường Thủ Đức","Phường","Linh Chiểu, Trường Thọ, Bình Thọ","TP. Thủ Đức",10.8494,106.7537),
        ("79","Phường Thủ Dầu Một","Phường","Phú Cường, Hiệp Thành, Chánh Nghĩa","TP. Thủ Dầu Một (Bình Dương)",10.9804,106.6519),
        ("79","Phường Vũng Tàu","Phường","Phường 1, Phường 2, Thắng Tam","TP. Vũng Tàu (BR-VT)",10.3460,107.0843),
        ("48","Phường Hải Châu","Phường","Hải Châu 1, Hải Châu 2, Nam Dương","Quận Hải Châu",16.0678,108.2208),
        ("48","Phường Hội An","Phường","Minh An, Cẩm Phô, Sơn Phong","TP. Hội An (Quảng Nam)",15.8801,108.3380),
        ("31","Phường Hồng Bàng","Phường","Hoàng Văn Thụ, Minh Khai, Quang Trung","Quận Hồng Bàng",20.8588,106.6805),
        ("31","Phường Hải Dương","Phường","Trần Hưng Đạo, Nguyễn Trãi, Trần Phú","TP. Hải Dương (Hải Dương)",20.9373,106.3146),
        ("92","Phường Ninh Kiều","Phường","Tân An, Thới Bình, Xuân Khánh","Quận Ninh Kiều",10.0365,105.7875),
        ("46","Phường Thuận Hóa","Phường","Phú Hội, Phú Nhuận, Vĩnh Ninh","Quận Thuận Hóa",16.4674,107.5955),
        ("22","Đặc khu Vân Đồn","Đặc khu","Thị trấn Cái Rồng và các xã đảo","Huyện Vân Đồn",21.0642,107.4275),
        ("56","Phường Nha Trang","Phường","Lộc Thọ, Tân Tiến, Phước Hòa","TP. Nha Trang",12.2451,109.1943),
        ("68","Phường Xuân Hương - Đà Lạt","Phường","Phường 1, Phường 2, Phường 3, Phường 4","TP. Đà Lạt",11.9465,108.4419)
    };

    // Cửa khẩu, cảng biển, kho fulfillment trọng điểm & phường trung tâm bổ sung (mã định danh cố định, idempotent).
    private static readonly (string pcode, string code, string name, string kind, string? merged, string oldDist, double lat, double lng)[] HubWards =
    {
        ("20","20CK01","Cửa khẩu Quốc tế Hữu Nghị","Cửa khẩu","Thị trấn Đồng Đăng","Huyện Cao Lộc (Lạng Sơn)",21.9708,106.7125),
        ("20","20CK02","Cửa khẩu Tân Thanh","Cửa khẩu","Xã Tân Thanh","Huyện Văn Lãng (Lạng Sơn)",21.9996,106.6472),
        ("22","22CK01","Cửa khẩu Quốc tế Móng Cái","Cửa khẩu","Phường Trần Phú - Hòa Lạc","TP. Móng Cái (Quảng Ninh)",21.5276,107.9718),
        ("10","10CK01","Cửa khẩu Quốc tế Lào Cai","Cửa khẩu","Phường Lào Cai","TP. Lào Cai",22.5056,103.9636),
        ("31","31CB01","Cảng Hải Phòng (Chùa Vẽ - Lạch Huyện)","Cảng biển","Đông Hải 1 - Cát Hải","Quận Hải An / Huyện Cát Hải",20.8502,106.7426),
        ("79","79CB01","Cảng Cát Lái (Tân Cảng Sài Gòn)","Cảng biển","Phường Cát Lái","TP. Thủ Đức (TP.HCM)",10.7574,106.7918),
        ("79","79KH01","Kho Thủ Đức (Fulfillment Hub Miền Nam)","Kho trung chuyển","Phường Linh Trung - Tân Phú","TP. Thủ Đức (TP.HCM)",10.8698,106.7834),
        ("01","01KH01","Kho Long Biên (Fulfillment Hub Miền Bắc)","Kho trung chuyển","Phường Phúc Lợi - Việt Hưng","Quận Long Biên (Hà Nội)",21.0456,105.9182),
        ("48","48KH01","Kho Đà Nẵng (Fulfillment Hub Miền Trung)","Kho trung chuyển","Phường Hòa Khánh Bắc","Quận Liên Chiểu (Đà Nẵng)",16.0775,108.1384),
        ("48","48CB01","Cảng Tiên Sa - Liên Chiểu","Cảng biển","Phường Thọ Quang","Quận Sơn Trà (Đà Nẵng)",16.1228,108.2215),
        ("72","72CK01","Cửa khẩu Quốc tế Mộc Bài","Cửa khẩu","Xã Lợi Thuận","Huyện Bến Cầu (Tây Ninh)",11.0776,106.1742),
        ("45","45CK01","Cửa khẩu Quốc tế Lao Bảo","Cửa khẩu","Thị trấn Lao Bảo","Huyện Hướng Hóa (Quảng Trị)",16.6203,106.5974),
        ("89","89CK01","Cửa khẩu Quốc tế Tịnh Biên","Cửa khẩu","Phường Tịnh Biên","Thị xã Tịnh Biên (An Giang)",10.6063,104.9389),
        ("70","70KH01","Kho vận ICD Sóng Thần - Biên Hòa","Kho trung chuyển","Phường An Bình","TP. Biên Hòa (Đồng Nai)",10.9032,106.7579),
        ("27","27KH01","Kho Công nghiệp Yên Phong - VSIP Bắc Ninh","Kho trung chuyển","Xã Yên Trung","Huyện Yên Phong (Bắc Ninh)",21.1984,105.9776),
        ("92","92KH01","Kho Trung chuyển Cần Thơ (Hub ĐBSCL)","Kho trung chuyển","Phường Hưng Phú","Quận Cái Răng (Cần Thơ)",10.0155,105.7924),
        ("56","56CB01","Cảng Quốc tế Cam Ranh","Cảng biển","Phường Cam Linh","TP. Cam Ranh (Khánh Hòa)",11.8842,109.1678),
        ("01","01KH02","Kho Nội Bài (Air Cargo Hub)","Kho trung chuyển","Xã Phú Minh","Huyện Sóc Sơn (Hà Nội)",21.2187,105.8042),
        ("79","79KH02","Kho Tân Sơn Nhất (Air Express Hub)","Kho trung chuyển","Phường 2","Quận Tân Bình (TP.HCM)",10.8185,106.6588),
        ("38","38W001","Phường Hạc Thành","Phường","Lam Sơn, Ba Đình, Điện Biên","TP. Thanh Hóa",19.8075,105.7764),
        ("40","40W001","Phường Thành Vinh","Phường","Hưng Bình, Lê Mao, Quang Trung","TP. Vinh (Nghệ An)",18.6754,105.6801),
        ("66","66W001","Phường Buôn Ma Thuột","Phường","Thắng Lợi, Tân Lợi, Tự An","TP. Buôn Ma Thuột (Đắk Lắk)",12.6797,108.0447)
    };

    private static string BuildBoundaryGeoJson(string code, string name, double lat, double lng, double areaKm2)
    {
        var halfSide = Math.Clamp(Math.Sqrt(Math.Max(200, areaKm2)) / 220.0, 0.14, 0.75);
        var f = CultureInfo.InvariantCulture;
        string Pt(double x, double y) => $"[{x.ToString("0.0000", f)},{y.ToString("0.0000", f)}]";
        var ring = string.Join(",",
            Pt(lng - halfSide * 0.9, lat + halfSide * 0.7),
            Pt(lng + halfSide * 0.95, lat + halfSide * 0.65),
            Pt(lng + halfSide * 1.05, lat - halfSide * 0.2),
            Pt(lng + halfSide * 0.55, lat - halfSide * 0.8),
            Pt(lng - halfSide * 0.85, lat - halfSide * 0.65),
            Pt(lng - halfSide * 1.0, lat + halfSide * 0.1),
            Pt(lng - halfSide * 0.9, lat + halfSide * 0.7));
        return $"{{\"type\":\"Feature\",\"properties\":{{\"code\":\"{code}\",\"name\":\"{name}\"}},\"geometry\":{{\"type\":\"Polygon\",\"coordinates\":[[{ring}]]}}}}";
    }

    public static async Task SeedAsync(AppDbContext db)
    {
        await db.Database.EnsureCreatedAsync();
        await MigrateSchemaAsync(db);

        await SeedRichEnterpriseDataAsync(db);
    }

    /// <summary>Backfill đầy đủ 34 tỉnh/TP, 63 đơn vị cũ, phường trọng điểm &amp; cửa khẩu/cảng/kho logistics — 100% idempotent.</summary>
    public static async Task SeedRichEnterpriseDataAsync(AppDbContext db)
    {
        // 1. Đảm bảo đủ 34 tỉnh/TP sau sáp nhập 2025 + backfill tọa độ/GeoJSON
        var existingProvinces = await db.Provinces.IgnoreQueryFilters().ToListAsync();
        var provByCode = existingProvinces.ToDictionary(p => p.Code, StringComparer.OrdinalIgnoreCase);
        bool provDirty = false;

        foreach (var x in P)
        {
            if (!provByCode.TryGetValue(x.code, out var pv))
            {
                pv = new Province
                {
                    Code = x.code,
                    Name = x.name,
                    Kind = x.kind,
                    Region = x.region,
                    MergedFrom = x.merged,
                    Latitude = x.lat,
                    Longitude = x.lng,
                    AreaKm2 = x.areaKm2,
                    Population = x.pop,
                    AdminCenter = x.center,
                    BoundaryGeoJson = BuildBoundaryGeoJson(x.code, x.name, x.lat, x.lng, x.areaKm2)
                };
                db.Provinces.Add(pv);
                provByCode[x.code] = pv;
                provDirty = true;
            }
            else if (pv.Latitude == null || pv.BoundaryGeoJson == null)
            {
                pv.Latitude = x.lat;
                pv.Longitude = x.lng;
                pv.AreaKm2 = x.areaKm2;
                pv.Population = x.pop;
                pv.AdminCenter = x.center;
                pv.BoundaryGeoJson = BuildBoundaryGeoJson(x.code, x.name, x.lat, x.lng, x.areaKm2);
                provDirty = true;
            }
        }
        if (provDirty) await db.SaveChangesAsync();

        // 2. Đảm bảo đủ ánh xạ tỉnh cũ (63 tỉnh trước 2025 → 34 tỉnh mới)
        var existingOlds = (await db.OldProvinces.IgnoreQueryFilters()
            .Select(o => new { o.NewProvinceId, o.OldName })
            .ToListAsync())
            .Select(o => $"{o.NewProvinceId}::{o.OldName}")
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        bool oldDirty = false;
        foreach (var p in provByCode.Values)
        {
            var names = string.IsNullOrWhiteSpace(p.MergedFrom)
                ? new[] { p.Name.Replace("TP. ", "").Replace("Thành phố ", "") }
                : p.MergedFrom.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            foreach (var nm in names)
            {
                var key = $"{p.Id}::{nm}";
                if (existingOlds.Contains(key)) continue;
                db.OldProvinces.Add(new OldProvince { OldName = nm, OldCode = "", NewProvinceId = p.Id });
                existingOlds.Add(key);
                oldDirty = true;
            }
        }
        if (oldDirty) await db.SaveChangesAsync();

        // 3. Đảm bảo các phường trọng điểm ban đầu + 22 cửa khẩu / cảng / kho fulfillment
        var existingWardCodes = (await db.Wards.IgnoreQueryFilters().Select(w => w.Code).ToListAsync())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var existingWardNames = (await db.Wards.IgnoreQueryFilters().Select(w => new { w.ProvinceId, w.Name }).ToListAsync())
            .Select(w => $"{w.ProvinceId}::{w.Name}")
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        bool wardDirty = false;
        int wc = 1;
        foreach (var w in W)
        {
            var seq = wc++;
            if (!provByCode.TryGetValue(w.pcode, out var pv)) continue;
            var nameKey = $"{pv.Id}::{w.name}";
            if (existingWardNames.Contains(nameKey)) continue;

            var code = pv.Code + seq.ToString("D3");
            if (existingWardCodes.Contains(code))
                code = $"{pv.Code}A{seq:D2}";
            if (existingWardCodes.Contains(code)) continue;

            db.Wards.Add(new Ward
            {
                Code = code,
                Name = w.name,
                Kind = w.kind,
                ProvinceId = pv.Id,
                MergedFrom = w.merged,
                OldDistrict = w.oldDist,
                Latitude = w.lat,
                Longitude = w.lng
            });
            existingWardCodes.Add(code);
            existingWardNames.Add(nameKey);
            wardDirty = true;
        }

        foreach (var hw in HubWards)
        {
            if (!provByCode.TryGetValue(hw.pcode, out var pv)) continue;
            var nameKey = $"{pv.Id}::{hw.name}";
            if (existingWardCodes.Contains(hw.code) || existingWardNames.Contains(nameKey)) continue;

            db.Wards.Add(new Ward
            {
                Code = hw.code,
                Name = hw.name,
                Kind = hw.kind,
                ProvinceId = pv.Id,
                MergedFrom = hw.merged,
                OldDistrict = hw.oldDist,
                Latitude = hw.lat,
                Longitude = hw.lng
            });
            existingWardCodes.Add(hw.code);
            existingWardNames.Add(nameKey);
            wardDirty = true;
        }
        if (wardDirty) await db.SaveChangesAsync();
    }

    private static async Task MigrateSchemaAsync(AppDbContext db)
    {
        if (db.Database.IsNpgsql())
        {
            var sql = new[]
            {
                "ALTER TABLE minigeo.\"Provinces\" ADD COLUMN IF NOT EXISTS \"Latitude\" double precision NULL",
                "ALTER TABLE minigeo.\"Provinces\" ADD COLUMN IF NOT EXISTS \"Longitude\" double precision NULL",
                "ALTER TABLE minigeo.\"Provinces\" ADD COLUMN IF NOT EXISTS \"AreaKm2\" double precision NULL",
                "ALTER TABLE minigeo.\"Provinces\" ADD COLUMN IF NOT EXISTS \"Population\" bigint NULL",
                "ALTER TABLE minigeo.\"Provinces\" ADD COLUMN IF NOT EXISTS \"AdminCenter\" text NULL",
                "ALTER TABLE minigeo.\"Provinces\" ADD COLUMN IF NOT EXISTS \"BoundaryGeoJson\" text NULL",
                "ALTER TABLE minigeo.\"Wards\" ADD COLUMN IF NOT EXISTS \"OldDistrict\" text NULL",
                "ALTER TABLE minigeo.\"Wards\" ADD COLUMN IF NOT EXISTS \"Latitude\" double precision NULL",
                "ALTER TABLE minigeo.\"Wards\" ADD COLUMN IF NOT EXISTS \"Longitude\" double precision NULL"
            };
            foreach (var s in sql)
            {
                try { await db.Database.ExecuteSqlRawAsync(s); }
                catch (Exception ex) { Console.Error.WriteLine($"[MiniGeo MigratePostgres] {ex.Message}"); }
            }
        }
        else if (db.Database.IsSqlite())
        {
            await AddSqliteColumnIfMissing(db, "Provinces", "Latitude", "REAL NULL");
            await AddSqliteColumnIfMissing(db, "Provinces", "Longitude", "REAL NULL");
            await AddSqliteColumnIfMissing(db, "Provinces", "AreaKm2", "REAL NULL");
            await AddSqliteColumnIfMissing(db, "Provinces", "Population", "INTEGER NULL");
            await AddSqliteColumnIfMissing(db, "Provinces", "AdminCenter", "TEXT NULL");
            await AddSqliteColumnIfMissing(db, "Provinces", "BoundaryGeoJson", "TEXT NULL");
            await AddSqliteColumnIfMissing(db, "Wards", "OldDistrict", "TEXT NULL");
            await AddSqliteColumnIfMissing(db, "Wards", "Latitude", "REAL NULL");
            await AddSqliteColumnIfMissing(db, "Wards", "Longitude", "REAL NULL");
        }
    }

    private static async Task AddSqliteColumnIfMissing(AppDbContext db, string table, string col, string def)
    {
        var conn = db.Database.GetDbConnection();
        if (conn.State != System.Data.ConnectionState.Open) await conn.OpenAsync();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"PRAGMA table_info(\"{table}\");";
        var exists = false;
        using (var reader = await cmd.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                if (string.Equals(reader.GetString(1), col, StringComparison.OrdinalIgnoreCase))
                {
                    exists = true;
                    break;
                }
            }
        }
        if (!exists)
            await db.Database.ExecuteSqlRawAsync($"ALTER TABLE \"{table}\" ADD COLUMN \"{col}\" {def};");
    }
}
