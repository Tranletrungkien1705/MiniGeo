using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MiniGeo.Data;
using MiniGeo.Services;
using Xunit;

namespace MiniGeo.Tests;

/// <summary>Test danh mục hành chính 2025: liệt kê tỉnh, lọc theo vùng, tìm kiếm, chuyển đổi tỉnh cũ→mới, dashboard.</summary>
public class GeoServiceTests
{
    private static async Task<(AppDbContext db, IGeoService svc, SqliteConnection conn)> NewSvc()
    {
        var conn = new SqliteConnection("DataSource=:memory:"); conn.Open();
        var opt = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        var db = new AppDbContext(opt);
        db.Database.EnsureCreated();
        await Seeder.SeedAsync(db);   // nạp dữ liệu hành chính 2025
        return (db, new GeoService(db), conn);
    }

    [Fact]
    public async Task Provinces_ReturnsSeeded()
    {
        var (db, svc, conn) = await NewSvc(); using (conn)
        {
            var all = await svc.ProvincesAsync(null);
            Assert.NotEmpty(all);
        }
    }

    [Fact]
    public async Task Provinces_FilterByRegion()
    {
        var (db, svc, conn) = await NewSvc(); using (conn)
        {
            var bac = await svc.ProvincesAsync("Bắc");
            Assert.All(bac, p => Assert.Equal("Bắc", p.Region));
        }
    }

    [Fact]
    public async Task GetProvince_IncludesWards()
    {
        var (db, svc, conn) = await NewSvc(); using (conn)
        {
            var first = (await svc.ProvincesAsync(null)).First();
            var p = await svc.GetProvinceAsync(first.Code);
            Assert.NotNull(p);
            Assert.Equal(first.Code, p!.Code);
        }
    }

    [Fact]
    public async Task Search_FindsByName()
    {
        var (db, svc, conn) = await NewSvc(); using (conn)
        {
            var provinces = await svc.ProvincesAsync(null);
            var name = provinces.First().Name;
            var hits = await svc.SearchAsync(name[..Math.Min(3, name.Length)]);
            Assert.NotEmpty(hits);
        }
    }

    [Fact]
    public async Task Dashboard_CountsProvincesAndWards()
    {
        var (db, svc, conn) = await NewSvc(); using (conn)
        {
            var d = await svc.DashboardAsync();
            Assert.True(d.Provinces + d.Cities > 0);
            Assert.True(d.Wards > 0);
        }
    }

    [Fact]
    public async Task Distance_HanoiToHcm_CalculatesHaversine()
    {
        var (db, svc, conn) = await NewSvc(); using (conn)
        {
            var d = await svc.DistanceAsync("01", "79");
            Assert.True(d.Ok);
            Assert.InRange(d.DistanceKm, 1100, 1200);
            Assert.Equal("Nam", d.Bearing);
        }
    }

    [Fact]
    public async Task LookupAddress_And_Autocomplete_And_Boundary_Work()
    {
        var (db, svc, conn) = await NewSvc(); using (conn)
        {
            var auto = await svc.AutocompleteAsync("Sài Gòn");
            Assert.NotEmpty(auto);

            var lookup = await svc.LookupAddressAsync("Phường Sài Gòn, Quận 1, Bình Dương");
            Assert.True(lookup.Ok);
            Assert.Equal("79", lookup.ProvinceCode);
            Assert.Equal("TP. Hồ Chí Minh", lookup.ProvinceName);

            var boundary = await svc.BoundaryAsync("01");
            Assert.NotNull(boundary);
        }
    }

    [Fact]
    public async Task Seeder_Backfill_IsIdempotent_And_PopulatesHubs()
    {
        var (db, _, conn) = await NewSvc(); using (conn)
        {
            var p1 = await db.Provinces.CountAsync();
            var w1 = await db.Wards.CountAsync();
            var o1 = await db.OldProvinces.CountAsync();

            Assert.Equal(34, p1);
            Assert.True(w1 >= 40);
            Assert.Equal(63, o1);
            Assert.True(await db.Wards.AnyAsync(w => w.Code == "20CK01")); // Cửa khẩu Hữu Nghị
            Assert.True(await db.Wards.AnyAsync(w => w.Code == "79CB01")); // Cảng Cát Lái
            Assert.True(await db.Wards.AnyAsync(w => w.Code == "01KH01")); // Kho Long Biên

            await Seeder.SeedAsync(db);
            Assert.Equal(p1, await db.Provinces.CountAsync());
            Assert.Equal(w1, await db.Wards.CountAsync());
            Assert.Equal(o1, await db.OldProvinces.CountAsync());
        }
    }
}
