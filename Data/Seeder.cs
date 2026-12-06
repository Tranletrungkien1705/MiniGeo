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

        if (!await db.Provinces.AnyAsync())
        {
            var provinces = P.Select(x => new Province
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
            }).ToList();
            db.Provinces.AddRange(provinces);
            await db.SaveChangesAsync();

            var byCode = provinces.ToDictionary(p => p.Code);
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
                    db.Wards.Add(new Ward
                    {
                        Code = pv.Code + wc++.ToString("D3"),
                        Name = w.name,
                        Kind = w.kind,
                        ProvinceId = pv.Id,
                        MergedFrom = w.merged,
                        OldDistrict = w.oldDist,
                        Latitude = w.lat,
                        Longitude = w.lng
                    });

            await db.SaveChangesAsync();
            return;
        }

        // Backfill tọa độ/diện tích/dân số cho DB đã seed từ phiên bản trước
        var metaByCode = P.ToDictionary(x => x.code);
        var existing = await db.Provinces.ToListAsync();
        bool dirty = false;
        foreach (var pv in existing)
        {
            if (metaByCode.TryGetValue(pv.Code, out var m) && (pv.Latitude == null || pv.BoundaryGeoJson == null))
            {
                pv.Latitude = m.lat;
                pv.Longitude = m.lng;
                pv.AreaKm2 = m.areaKm2;
                pv.Population = m.pop;
                pv.AdminCenter = m.center;
                pv.BoundaryGeoJson = BuildBoundaryGeoJson(m.code, m.name, m.lat, m.lng, m.areaKm2);
                dirty = true;
            }
        }
        if (dirty) await db.SaveChangesAsync();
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
